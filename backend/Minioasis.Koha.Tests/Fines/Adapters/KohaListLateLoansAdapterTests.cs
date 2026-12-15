using Microsoft.Extensions.Logging;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Outcomes;
using Minioasis.Application.Fines.Results;
using Minioasis.Koha.Tests.Loans.TestDoubles;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Koha.Tests.Fines.Adapters;

public sealed class KohaListLateLoansAdapterTests
{
    private static readonly DateTimeOffset StartOfToday = new(2026, 12, 15, 0, 0, 0, TimeSpan.FromHours(8));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Part_036_3_asks_for_the_loans_of_every_patron_due_before_the_cut_off_in_one_request_with_the_item()
    {
        using var host = new KohaTestHost(api: Answer(() => Checkouts()));

        await ListAsync(host, 42, 7);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("/api/v1/checkouts", request.Uri.AbsolutePath);
        var parameters = Parameters(request.Uri);
        Assert.Equal("-1", parameters["_per_page"]);
        Assert.Equal(
            """{"patron_id":{"-in":[42,7]},"due_date":{"<":"2026-12-15T00:00:00+08:00"}}""",
            parameters["q"]);
        Assert.Equal(["item"], request.Headers.GetValues("x-koha-embed"));
    }

    [Fact]
    public async Task Returns_each_loan_with_its_patron_its_due_date_time_at_kohas_offset_and_the_copys_price()
    {
        var priced = KohaLoans.Item(1);
        priced["replacement_price"] = 45.9;
        priced.Remove("biblio");
        using var host = new KohaTestHost(api: Answer(() => Checkouts(
            Checkout(42, "2026-12-02T23:59:00+08:00", priced),
            Checkout(7, "2026-12-10T23:59:00+08:00", KohaLoans.Item(2)))));

        var result = await ListAsync(host, 42, 7);

        Assert.True(result.IsRead);
        Assert.Equal(
            [
                (42, DateTimeOffset.Parse("2026-12-02T23:59:00+08:00", CultureInfo.InvariantCulture), (decimal?)45.9m),
                (7, DateTimeOffset.Parse("2026-12-10T23:59:00+08:00", CultureInfo.InvariantCulture), null),
            ],
            result.Value.Select(loan => (loan.PatronId.Value, loan.Loan.DueAt, loan.Loan.Price)));
        Assert.Equal(TimeSpan.FromHours(8), result.Value[0].Loan.DueAt.Offset);
    }

    public static TheoryData<string, string> UnusableAnswers => new()
    {
        { "not an array", "{}" },
        { "not JSON", "<html>" },
        { "checkout that is not an object", "[1]" },
        { "without a patron", Unusable(checkout => checkout.Remove("patron_id")) },
        { "patron 0", Unusable(checkout => checkout["patron_id"] = 0) },
        { "without a due date", Unusable(checkout => checkout.Remove("due_date")) },
        { "due date without an offset", Unusable(checkout => checkout["due_date"] = "2026-12-02 23:59:00") },
        { "without an item", Unusable(checkout => checkout.Remove("item")) },
        { "price a string", Unusable(checkout => checkout["item"]!["replacement_price"] = "45.90") },
    };

    [Theory]
    [MemberData(nameof(UnusableAnswers))]
    public async Task An_answer_that_cannot_be_used_is_an_invalid_response(string name, string json)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, json)));

        var result = await ListAsync(host, 42);

        Assert.True(result.Outcome == FinesGatewayOutcome.InvalidResponse, $"{name}: {result.Outcome}");
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, FinesGatewayOutcome.Unavailable)]
    [InlineData(HttpStatusCode.ServiceUnavailable, FinesGatewayOutcome.Unavailable)]
    [InlineData(HttpStatusCode.Forbidden, FinesGatewayOutcome.AuthenticationFailed)]
    [InlineData(HttpStatusCode.BadRequest, FinesGatewayOutcome.InvalidResponse)]
    public async Task Each_failed_answer_is_translated_as_in_brief_001_and_logged_without_the_patrons(HttpStatusCode status, FinesGatewayOutcome outcome)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"Something went wrong"}""")));

        var result = await ListAsync(host, 4242);

        Assert.Equal(outcome, result.Outcome);
        var logged = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Equal((int)status, logged.Values["KohaStatus"]);
        Assert.DoesNotContain("4242", logged.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_connection_failure_is_unavailable()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        var result = await ListAsync(host, 42);

        Assert.Equal(FinesGatewayOutcome.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task The_deadline_expiring_is_unavailable()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return Checkouts();
        });

        var pending = Gateway(host).ListLateLoansAsync([KohaLoans.Patron(42)], StartOfToday, CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var result = await pending.WaitAsync(Wait.Limit, Token);
        Assert.Equal(FinesGatewayOutcome.Unavailable, result.Outcome);
    }

    private static string Unusable(Action<JsonObject> change)
    {
        var checkout = Checkout(42, "2026-12-02T23:59:00+08:00", KohaLoans.Item());
        change(checkout);
        return new JsonArray(checkout).ToJsonString();
    }

    private static JsonObject Checkout(int patronId, string dueDate, JsonObject item)
    {
        var checkout = KohaLoans.Checkout(item["item_id"]!.GetValue<int>(), patronId, dueDate: dueDate);
        checkout["item"] = item;
        return checkout;
    }

    private static HttpResponseMessage Checkouts(params JsonObject[] checkouts) =>
        KohaResponses.Json(HttpStatusCode.OK, new JsonArray([.. checkouts]).ToJsonString());

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Dictionary<string, string> Parameters(Uri uri) =>
        uri.Query.TrimStart('?').Split('&')
            .Select(pair => pair.Split('=', 2))
            .ToDictionary(pair => pair[0], pair => Uri.UnescapeDataString(pair[1]));

    private static IListLateLoansGateway Gateway(KohaTestHost host) => host.Resolve<IListLateLoansGateway>();

    private static Task<FinesGatewayResult<IReadOnlyList<PatronLateLoan>>> ListAsync(KohaTestHost host, params int[] patronIds) =>
        Gateway(host)
            .ListLateLoansAsync([.. patronIds.Select(KohaLoans.Patron)], StartOfToday, Token)
            .WaitAsync(Wait.Limit, Token);
}
