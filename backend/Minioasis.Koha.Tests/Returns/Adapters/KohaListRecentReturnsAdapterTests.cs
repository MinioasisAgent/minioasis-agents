using Microsoft.Extensions.Logging;
using Minioasis.Application.Returns.Abstractions;
using Minioasis.Application.Returns.Models;
using Minioasis.Application.Shared.Errors;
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
    public async Task Rule_016_6_asks_for_one_page_of_the_newest_loans_with_a_return_time_with_the_book_and_the_patron()
    {
        using var host = new KohaTestHost(api: Answer(() => Checkouts()));

        await ListAsync(host, Page(3, 25));

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(
            "https://koha.test/api/v1/checkouts?checked_in=true&q=%7B%22checkin_date%22%3A%7B%22%21%3D%22%3Anull%7D%7D&_order_by=-checkin_date,-checkout_id&_page=3&_per_page=25",
            request.Uri.AbsoluteUri);
        Assert.Equal("""{"checkin_date":{"!=":null}}""", System.Web.HttpUtility.ParseQueryString(request.Uri.Query)["q"]);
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

        Assert.Equal(130, result.Total);
        Assert.Equal(["MO-0001", "MO-0002"], result.Entries.Select(loan => loan.Barcode));
        var first = result.Entries[0];
        Assert.Equal((233, "The Little Prince"), (first.BibliographicRecordId, first.Title));
        Assert.Equal(DateTimeOffset.Parse("2026-12-09T16:52:11+08:00", CultureInfo.InvariantCulture), first.ReturnedAt);
        Assert.Equal(TimeSpan.FromHours(8), first.ReturnedAt.Offset);
        Assert.Equal(DateTimeOffset.Parse("2026-12-23T23:59:00+08:00", CultureInfo.InvariantCulture), first.DueAt);
        Assert.Equal((42, KohaReturns.PatronCardNumber, KohaReturns.PatronFirstName, "Tan"), (first.Patron!.Id.Value, first.Patron.CardNumber, first.Patron.FirstName, first.Patron.LastName));
        var second = result.Entries[1].Patron!;
        Assert.Equal((43, (string?)null, (string?)null, "Lim"), (second.Id.Value, second.CardNumber, second.FirstName, second.LastName));
    }

    [Fact]
    public async Task Rule_008_6_a_loan_whose_book_and_patron_koha_no_longer_holds_is_kept_without_them()
    {
        using var host = new KohaTestHost(api: Answer(() => Checkouts("1", Returned(item: null, patron: null))));

        var result = await ListAsync(host);

        var loan = Assert.Single(result.Entries);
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

        Assert.Equal(12, result.Total);
        Assert.Empty(result.Entries);
    }

    public static TheoryData<string, string, string?> UnusableAnswers => new()
    {
        { "not an array", "{}", "0" },
        { "not JSON", "<html>", "0" },
        { "a loan that is not an object", "[1]", "1" },
        { "a loan without a return date-time", """[{"checkout_id":1,"due_date":"2026-12-23T23:59:00+08:00","item":null,"patron":null}]""", "1" },
        { "a loan whose return date-time is null", """[{"checkout_id":1,"checkin_date":null,"due_date":"2026-12-23T23:59:00+08:00","item":null,"patron":null}]""", "1" },
        { "a due date-time without an offset", """[{"checkout_id":1,"checkin_date":"2026-12-09T16:52:11+08:00","due_date":"2026-12-23 23:59:00","item":null,"patron":null}]""", "1" },
        { "no total", "[]", null },
        { "a total that is not a number", "[]", "many" },
        { "a negative total", "[]", "-1" },
        { "a total below the loans", """[{"checkout_id":1,"checkin_date":"2026-12-09T16:52:11+08:00","due_date":"2026-12-23T23:59:00+08:00","item":null,"patron":null}]""", "0" },
    };

    [Theory]
    [MemberData(nameof(UnusableAnswers))]
    public async Task Rule_016_7_an_answer_that_cannot_be_used_is_an_invalid_response(string name, string json, string? total)
    {
        using var host = new KohaTestHost(api: Answer(() => WithTotal(KohaResponses.Json(HttpStatusCode.OK, json), total)));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => ListAsync(host));

        Assert.True(failure.Failure == KohaErrorDefinitions.InvalidResponse, $"{name}: {failure.Failure.Code}");
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "koha.unavailable")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "koha.unavailable")]
    [InlineData(HttpStatusCode.BadRequest, "koha.invalid_response")]
    public async Task Each_failed_answer_is_translated_as_in_brief_001(HttpStatusCode status, string code)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"Something went wrong"}""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => ListAsync(host));

        Assert.Equal(code, failure.Failure.Code);
        var logged = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains($"status {(int)status}", logged.Message, StringComparison.Ordinal);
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

    private static Task<ListedPage<ReturnedLoan>> ListAsync(KohaTestHost host, ListPage? page = null) =>
        host.Resolve<IListRecentReturnsGateway>()
            .ListRecentReturnsAsync(page ?? Page(1, 20), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
