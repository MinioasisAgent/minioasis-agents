using Microsoft.Extensions.Logging;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Koha.Tests.Loans.TestDoubles;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Koha.Tests.Loans.Adapters;

public sealed class KohaListPatronLoansAdapterTests
{
    [Fact]
    public async Task Rule_007_9_asks_for_every_current_loan_with_the_item_and_its_title_embedded()
    {
        using var host = new KohaTestHost(api: Answer(() => Checkouts()));

        await ListAsync(host, 42);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/patrons/42/checkouts?_per_page=-1"), request.Uri);
        Assert.Equal(["item.biblio"], request.Headers.GetValues("x-koha-embed"));
        Assert.Null(request.Body);
    }

    [Fact]
    public async Task Returns_each_loan_with_its_item_title_and_date_times_at_kohas_offset()
    {
        using var host = new KohaTestHost(api: Answer(() => Checkouts(
            Checkout(KohaLoans.Item(232, 233, "MO-0001", "The Little Prince"), "2026-12-09T00:21:46+08:00", "2026-12-23T23:59:00+08:00"),
            Checkout(KohaLoans.Item(300, 301, null, ""), "2026-12-01T10:00:00+08:00", "2026-12-15T23:59:00+08:00"))));

        var result = await ListAsync(host, 42);

        Assert.Equal(2, result!.Count);
        var first = result![0];
        Assert.Equal((232, 233, "MO-0001", "The Little Prince"), (first.ItemId.Value, first.BibliographicRecordId, first.Barcode, first.Title));
        Assert.Equal(DateTimeOffset.Parse("2026-12-09T00:21:46+08:00", CultureInfo.InvariantCulture), first.CheckedOutAt);
        Assert.Equal(TimeSpan.FromHours(8), first.CheckedOutAt.Offset);
        Assert.Equal(DateTimeOffset.Parse("2026-12-23T23:59:00+08:00", CultureInfo.InvariantCulture), first.DueAt);
        var second = result![1];
        Assert.Equal((300, 301, (string?)null, (string?)null), (second.ItemId.Value, second.BibliographicRecordId, second.Barcode, second.Title));
    }

    [Fact]
    public async Task Rule_021_9_each_loan_carries_its_checkout_number_and_kohas_renewal_count()
    {
        var checkout = Checkout(KohaLoans.Item(232));
        checkout["checkout_id"] = 215;
        checkout["renewals_count"] = 3;
        using var host = new KohaTestHost(api: Answer(() => Checkouts(checkout)));

        var result = await ListAsync(host, 42);

        var loan = Assert.Single(result!);
        Assert.Equal(215, loan.LoanId.Value);
        Assert.Equal(3, loan.Renewals);
    }

    /// <summary>Koha writes <c>replacement_price</c> as a number, such as 45.9, or <c>null</c> (test Koha, 26.11, 2026-12-13).</summary>
    [Fact]
    public async Task Rule_031_1_each_loan_carries_the_items_price_and_none_for_null_0_or_a_missing_price()
    {
        var priced = KohaLoans.Item(1);
        priced["replacement_price"] = 45.9;
        var empty = KohaLoans.Item(2);
        empty["replacement_price"] = null;
        var zero = KohaLoans.Item(3);
        zero["replacement_price"] = 0;
        using var host = new KohaTestHost(api: Answer(() => Checkouts(
            Checkout(priced.DeepClone().AsObject()),
            Checkout(empty.DeepClone().AsObject()),
            Checkout(zero.DeepClone().AsObject()),
            Checkout(KohaLoans.Item(4)))));

        var result = await ListAsync(host, 42);

        Assert.Equal([45.9m, null, null, null], result!.Select(loan => loan.Price));
    }

    [Fact]
    public async Task An_item_without_its_bibliographic_record_has_no_title_and_no_title_number()
    {
        var item = KohaLoans.Item(232);
        item["biblio"] = null;
        using var host = new KohaTestHost(api: Answer(() => Checkouts(Checkout(item.DeepClone().AsObject()))));

        var result = await ListAsync(host, 42);

        var loan = Assert.Single(result!);
        Assert.Null(loan.BibliographicRecordId);
        Assert.Null(loan.Title);
        Assert.Equal("MO-0001", loan.Barcode);
    }

    [Fact]
    public async Task Returns_no_loans_for_a_patron_without_loans()
    {
        using var host = new KohaTestHost(api: Answer(() => Checkouts()));

        var result = await ListAsync(host, 42);

        Assert.Empty(result!);
    }

    [Fact]
    public async Task A_404_not_found_is_a_patron_that_koha_does_not_have()
    {
        using var host = new KohaTestHost(api: Answer(() =>
            KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Patron not found","error_code":"not_found"}""")));

        Assert.Null(await ListAsync(host, 42));
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    public static TheoryData<string, string> UnusableAnswers => new()
    {
        { "not an array", "{}" },
        { "not JSON", "<html>" },
        { "checkout without an item", """[{"checkout_id":1,"item_id":232,"checkout_date":"2026-12-09T00:21:46+08:00","due_date":"2026-12-23T23:59:00+08:00"}]""" },
        { "checkout without a due date", $$"""[{"item":{{KohaLoans.Item().ToJsonString()}},"checkout_date":"2026-12-09T00:21:46+08:00"}]""" },
        { "due date without an offset", $$"""[{"item":{{KohaLoans.Item().ToJsonString()}},"checkout_date":"2026-12-09T00:21:46+08:00","due_date":"2026-12-23 23:59:00"}]""" },
        { "checkout that is not an object", "[1]" },
        { "checkout without a checkout number", Unusable(checkout => checkout.Remove("checkout_id")) },
        { "checkout number 0", Unusable(checkout => checkout["checkout_id"] = 0) },
        { "renewal count missing", Unusable(checkout => checkout.Remove("renewals_count")) },
        { "renewal count null", Unusable(checkout => checkout["renewals_count"] = null) },
        { "renewal count negative", Unusable(checkout => checkout["renewals_count"] = -1) },
        { "renewal count a string", Unusable(checkout => checkout["renewals_count"] = "1") },
        { "price a string", Unusable(checkout => checkout["item"]!["replacement_price"] = "45.90") },
    };

    [Theory]
    [MemberData(nameof(UnusableAnswers))]
    public async Task Rule_007_10_an_answer_that_cannot_be_used_is_an_invalid_response(string name, string json)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, json)));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => ListAsync(host, 42));

        Assert.True(failure.Failure == KohaErrorDefinitions.InvalidResponse, $"{name}: {failure.Failure.Code}");
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "koha.unavailable")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "koha.unavailable")]
    [InlineData(HttpStatusCode.BadRequest, "koha.invalid_response")]
    [InlineData(HttpStatusCode.NotFound, "koha.invalid_response")]
    public async Task Rule_007_10_each_failed_answer_is_translated_as_in_brief_001(HttpStatusCode status, string code)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"Something went wrong"}""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => ListAsync(host, 42));

        Assert.Equal(code, failure.Failure.Code);
        var logged = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains($"status {(int)status}", logged.Message, StringComparison.Ordinal);
    }

    /// <summary>A list with one checkout, changed by <paramref name="change"/>.</summary>
    private static string Unusable(Action<JsonObject> change)
    {
        var checkout = Checkout(KohaLoans.Item());
        change(checkout);
        return new JsonArray(checkout).ToJsonString();
    }

    private static JsonObject Checkout(
        JsonObject item,
        string checkoutDate = "2026-12-09T00:21:46+08:00",
        string dueDate = "2026-12-23T23:59:00+08:00")
    {
        var checkout = KohaLoans.Checkout(item["item_id"]!.GetValue<int>(), 42, checkoutDate, dueDate);
        checkout["item"] = item;
        return checkout;
    }

    private static HttpResponseMessage Checkouts(params JsonObject[] checkouts) =>
        KohaResponses.Json(HttpStatusCode.OK, new JsonArray([.. checkouts]).ToJsonString());

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<IReadOnlyList<CurrentLoan>?> ListAsync(KohaTestHost host, int patronId) =>
        host.Resolve<IListPatronLoansGateway>()
            .ListPatronLoansAsync(KohaLoans.Patron(patronId), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
