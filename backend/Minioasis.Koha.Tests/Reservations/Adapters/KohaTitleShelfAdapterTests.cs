using Microsoft.Extensions.Logging;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using Xunit;
using static Minioasis.Koha.Tests.Reservations.TestDoubles.KohaHolds;

namespace Minioasis.Koha.Tests.Reservations.Adapters;

public sealed class KohaTitleShelfAdapterTests
{
    [Fact]
    public async Task Rule_023_3_asks_for_every_copy_of_the_title_with_the_title_embedded()
    {
        using var host = new KohaTestHost(api: Answer(() => Array()));

        await CopiesAsync(host, 977);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/biblios/977/items?_per_page=-1"), request.Uri);
        Assert.Equal(["biblio.title"], request.Headers.GetValues("x-koha-embed"));
    }

    [Fact]
    public async Task Rules_023_3_and_10_reads_each_copys_statuses_whether_it_is_on_loan_its_barcode_and_the_title()
    {
        var withoutBarcode = Item(1012);
        withoutBarcode.Remove("external_id");
        using var host = new KohaTestHost(api: Answer(() => Array(
            Item(1010, checkedOutDate: "2026-12-11"),
            Item(1011, lost: 1, withdrawn: 2, effectiveNotForLoan: 1),
            withoutBarcode)));

        var result = await CopiesAsync(host, 977);

        Assert.Equal("The Little Prince", result?.Title);
        Assert.Equal(
            [(1010, 0, 0, 0, true, "MO-1010"), (1011, 1, 2, 1, false, "MO-1011"), (1012, 0, 0, 0, false, null)],
            result!.Copies.Select(copy => (copy.ItemId.Value, copy.LostStatus, copy.Withdrawn, copy.NotForLoanStatus, copy.CheckedOut, copy.Barcode)));
    }

    [Fact]
    public async Task A_title_without_copies_has_no_copies_and_no_title()
    {
        using var host = new KohaTestHost(api: Answer(() => Array()));

        var result = await CopiesAsync(host, 977);

        Assert.NotNull(result);
        Assert.Null(result.Title);
        Assert.Empty(result.Copies);
    }

    [Fact]
    public async Task Rule_023_3_a_404_not_found_is_a_title_that_koha_does_not_have()
    {
        using var host = new KohaTestHost(api: Answer(() =>
            KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Bibliographic record not found","error_code":"not_found"}""")));

        Assert.Null(await CopiesAsync(host, 999999));
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Theory]
    [InlineData("lost_status")]
    [InlineData("withdrawn")]
    [InlineData("effective_not_for_loan_status")]
    [InlineData("item_id")]
    public async Task A_copy_without_a_whole_number_that_the_rules_read_is_an_invalid_response(string field)
    {
        var item = Item(1010);
        item[field] = null;
        using var host = new KohaTestHost(api: Answer(() => Array(item)));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => CopiesAsync(host, 977));

        Assert.Same(KohaErrorDefinitions.InvalidResponse, failure.Failure);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "koha.unavailable")]
    [InlineData(HttpStatusCode.NotFound, "koha.invalid_response")]
    public async Task Rule_023_9_each_failed_read_of_the_copies_is_translated_as_in_brief_001(HttpStatusCode status, string code)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"Something went wrong"}""")));

        Assert.Equal(code, (await Assert.ThrowsAsync<KohaFailedException>(() => CopiesAsync(host, 977))).Failure.Code);
    }

    [Fact]
    public async Task Rule_023_4_asks_for_every_current_hold_of_the_title_and_reads_the_copy_each_names()
    {
        using var host = new KohaTestHost(api: Answer(() => Array(Hold(36, patronId: 7, status: "W", priority: 0, itemId: 1010), Hold(37))));

        var result = await HoldsAsync(host, 977);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(new Uri("https://koha.test/api/v1/holds?biblio_id=977&_match=exact&_per_page=-1"), request.Uri);
        Assert.Equal([(7, (int?)1010), (42, (int?)null)], result.Select(hold => (hold.PatronId.Value, hold.ItemId)));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "koha.unavailable")]
    [InlineData(HttpStatusCode.BadRequest, "koha.invalid_response")]
    public async Task Rule_023_9_each_failed_read_of_the_titles_holds_is_translated_as_in_brief_001(HttpStatusCode status, string code)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"Something went wrong"}""")));

        Assert.Equal(code, (await Assert.ThrowsAsync<KohaFailedException>(() => HoldsAsync(host, 977))).Failure.Code);
    }

    [Fact]
    public async Task Rules_023_10_and_11_reads_whether_each_hold_is_suspended()
    {
        var withoutFlag = Hold(38);
        withoutFlag.Remove("suspended");
        var suspended = Hold(37);
        suspended["suspended"] = true;
        using var host = new KohaTestHost(api: Answer(() => Array(Hold(36), suspended, withoutFlag)));

        var result = await HoldsAsync(host, 977);

        Assert.Equal([false, true, false], result.Select(hold => hold.Suspended));
    }

    [Fact]
    public async Task A_hold_whose_suspended_is_not_a_boolean_is_an_invalid_response()
    {
        var hold = Hold(36);
        hold["suspended"] = "yes";
        using var host = new KohaTestHost(api: Answer(() => Array(hold)));

        Assert.Same(KohaErrorDefinitions.InvalidResponse, (await Assert.ThrowsAsync<KohaFailedException>(() => HoldsAsync(host, 977))).Failure);
    }

    [Fact]
    public async Task A_hold_of_the_title_that_cannot_be_read_is_an_invalid_response()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, """[{"hold_id":36}]""")));

        Assert.Same(KohaErrorDefinitions.InvalidResponse, (await Assert.ThrowsAsync<KohaFailedException>(() => HoldsAsync(host, 977))).Failure);
    }

    private static Task<TitleCopies?> CopiesAsync(KohaTestHost host, int titleId) =>
        host.Resolve<ITitleShelfGateway>()
            .ListTitleCopiesAsync(Title(titleId), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static Task<IReadOnlyList<StoredReservation>> HoldsAsync(KohaTestHost host, int titleId) =>
        host.Resolve<ITitleShelfGateway>()
            .ListTitleReservationsAsync(Title(titleId), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
