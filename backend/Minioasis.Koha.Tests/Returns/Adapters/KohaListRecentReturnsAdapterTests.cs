using Microsoft.Extensions.Logging;
using Minioasis.Application.Returns.Abstractions;
using Minioasis.Application.Returns.Outcomes;
using Minioasis.Application.Returns.Results;
using Minioasis.Application.Shared.Models;
using Minioasis.Koha.Tests.Returns.TestDoubles;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Koha.Tests.Returns.Adapters;

public sealed class KohaListRecentReturnsAdapterTests
{
    [Fact]
    public async Task Rule_016_6_asks_for_one_page_of_the_newest_returned_loans_with_the_book_and_the_patron()
    {
        using var host = new KohaTestHost(api: Answer(() => Checkouts()));

        await ListAsync(host, Page(3, 25));

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/checkouts?checked_in=true&_order_by=-checkin_date&_page=3&_per_page=25"), request.Uri);
        Assert.Equal(["item.biblio,patron"], request.Headers.GetValues("x-koha-embed"));
        Assert.Null(request.Body);
    }

    [Fact]
    public async Task Rule_008_6_keeps_kohas_order_and_reads_each_loan_and_rule_016_6_returns_kohas_total()
    {
        using var host = new KohaTestHost(api: Answer(() => Checkouts(
            "130",
            Returned(KohaReturns.Item(232, 233, "MO-0001", "The Little Prince"), KohaReturns.Patron(42), "2026-12-09T16:52:11+08:00"),
            Returned(KohaReturns.Item(300, 301, "MO-0002", "Emil"), KohaReturns.Patron(43, null, null, "Lim"), "2026-12-09T16:00:00+08:00"))));

        var result = await ListAsync(host);

        Assert.True(result.IsListed);
        Assert.Equal(130, result.Total);
        Assert.Equal(["MO-0001", "MO-0002"], result.Loans.Select(loan => loan.Barcode));
        var first = result.Loans[0];
        Assert.Equal((233, "The Little Prince"), (first.BibliographicRecordId, first.Title));
        Assert.Equal(DateTimeOffset.Parse("2026-12-09T16:52:11+08:00", CultureInfo.InvariantCulture), first.ReturnedAt);
        Assert.Equal(TimeSpan.FromHours(8), first.ReturnedAt.Offset);
        Assert.Equal(DateTimeOffset.Parse("2026-12-23T23:59:00+08:00", CultureInfo.InvariantCulture), first.DueAt);
        Assert.Equal((42, KohaReturns.PatronCardNumber, KohaReturns.PatronFirstName, "Tan"), (first.Patron!.Id.Value, first.Patron.CardNumber, first.Patron.FirstName, first.Patron.LastName));
        var second = result.Loans[1].Patron!;
        Assert.Equal((43, (string?)null, (string?)null, "Lim"), (second.Id.Value, second.CardNumber, second.FirstName, second.LastName));
    }

    [Fact]
    public async Task Rule_008_6_a_loan_whose_book_and_patron_koha_no_longer_holds_is_kept_without_them()
    {
        using var host = new KohaTestHost(api: Answer(() => Checkouts("1", Returned(item: null, patron: null))));

        var result = await ListAsync(host);

        var loan = Assert.Single(result.Loans!);
        Assert.Null(loan.Barcode);
        Assert.Null(loan.Title);
        Assert.Null(loan.BibliographicRecordId);
        Assert.Null(loan.Patron);
        Assert.Equal(DateTimeOffset.Parse("2026-12-09T16:52:11+08:00", CultureInfo.InvariantCulture), loan.ReturnedAt);
    }

    [Fact]
    public async Task Rule_016_5_a_page_past_the_end_has_no_loans_and_kohas_total()
    {
        using var host = new KohaTestHost(api: Answer(() => Checkouts("12")));

        var result = await ListAsync(host, Page(5, 20));

        Assert.True(result.IsListed);
        Assert.Equal(12, result.Total);
        Assert.Empty(result.Loans);
    }

    public static TheoryData<string, string, string?> UnusableAnswers => new()
    {
        { "not an array", "{}", "0" },
        { "not JSON", "<html>", "0" },
        { "a loan that is not an object", "[1]", "1" },
        { "a loan without a return date-time", """[{"checkout_id":1,"due_date":"2026-12-23T23:59:00+08:00","item":null,"patron":null}]""", "1" },
        { "a due date-time without an offset", """[{"checkout_id":1,"checkin_date":"2026-12-09T16:52:11+08:00","due_date":"2026-12-23 23:59:00","item":null,"patron":null}]""", "1" },
        { "no total", "[]", null },
        { "a total that is not a number", "[]", "many" },
        { "a negative total", "[]", "-1" },
        { "a total below the loans", """[{"checkout_id":1,"checkin_date":"2026-12-09T16:52:11+08:00","due_date":"2026-12-23T23:59:00+08:00","item":null,"patron":null}]""", "0" },
    };

    [Theory]
    [MemberData(nameof(UnusableAnswers))]
    public async Task Rule_016_7_an_answer_that_cannot_be_used_is_an_invalid_response_with_no_loans(string name, string json, string? total)
    {
        using var host = new KohaTestHost(api: Answer(() => WithTotal(KohaResponses.Json(HttpStatusCode.OK, json), total)));

        var result = await ListAsync(host);

        Assert.True(result.Outcome == ListRecentReturnsOutcome.InvalidResponse, $"{name}: {result.Outcome}");
        Assert.Null(result.Loans);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, ListRecentReturnsOutcome.Unavailable)]
    [InlineData(HttpStatusCode.ServiceUnavailable, ListRecentReturnsOutcome.Unavailable)]
    [InlineData(HttpStatusCode.Forbidden, ListRecentReturnsOutcome.AuthenticationFailed)]
    [InlineData(HttpStatusCode.BadRequest, ListRecentReturnsOutcome.InvalidResponse)]
    public async Task Each_failed_answer_is_translated_as_in_brief_001(HttpStatusCode status, ListRecentReturnsOutcome outcome)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"Something went wrong"}""")));

        var result = await ListAsync(host);

        Assert.Equal(outcome, result.Outcome);
        var logged = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Equal((int)status, logged.Values["KohaStatus"]);
    }

    [Fact]
    public async Task A_connection_failure_is_unavailable()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        var result = await ListAsync(host);

        Assert.Equal(ListRecentReturnsOutcome.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task The_deadline_expiring_is_unavailable()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return Checkouts();
        });

        var pending = host.Resolve<IListRecentReturnsGateway>().ListRecentReturnsAsync(Page(1, 20), CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var result = await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
        Assert.Equal(ListRecentReturnsOutcome.Unavailable, result.Outcome);
    }

    private static JsonObject Returned(JsonObject? item, JsonObject? patron, string checkinDate = "2026-12-09T16:52:11+08:00")
    {
        var checkout = KohaReturns.Checkout(patron, checkinDate);
        checkout["item"] = item;
        return checkout;
    }

    private static HttpResponseMessage Checkouts(string total = "0", params JsonObject[] checkouts) =>
        WithTotal(KohaResponses.Json(HttpStatusCode.OK, new JsonArray([.. checkouts]).ToJsonString()), total);

    private static HttpResponseMessage WithTotal(HttpResponseMessage response, string? total)
    {
        if (total is not null)
        {
            response.Headers.Add("X-Total-Count", total);
        }

        return response;
    }

    private static ListPage Page(int number, int size) =>
        ListPage.TryCreate(number, size, out var page) ? page : throw new ArgumentOutOfRangeException(nameof(number));

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<ListRecentReturnsGatewayResult> ListAsync(KohaTestHost host, ListPage? page = null) =>
        host.Resolve<IListRecentReturnsGateway>()
            .ListRecentReturnsAsync(page ?? Page(1, 20), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
