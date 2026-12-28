using Microsoft.Extensions.Logging;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Shared.Errors;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;
using static Minioasis.Koha.Tests.Reservations.TestDoubles.KohaHolds;
using KohaReturns = Minioasis.Koha.Tests.Returns.TestDoubles.KohaReturns;

namespace Minioasis.Koha.Tests.Reservations.Adapters;

public sealed class KohaSetAsideCopyAdapterTests
{
    [Fact]
    public async Task Rule_023_11_finds_the_copy_by_its_exact_barcode()
    {
        using var host = new KohaTestHost(api: Answer(() => Array(Item(1012))));

        var result = await FindAsync(host, "MO 1012/a");

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/items?external_id=MO%201012%2Fa&_match=exact"), request.Uri);
        Assert.Equal((977, 1012, false, "MO-1012"), (result!.TitleId.Value, result.Copy.ItemId.Value, result.Copy.CheckedOut, result.Copy.Barcode));
    }

    [Fact]
    public async Task Rule_023_11_reads_the_values_that_decide_whether_the_copy_is_on_the_shelf()
    {
        using var host = new KohaTestHost(api: Answer(() => Array(Item(1012, lost: 1, withdrawn: 2, effectiveNotForLoan: 1, checkedOutDate: "2026-12-11"))));

        var copy = (await FindAsync(host, "MO-1012"))!.Copy;

        Assert.Equal((1, 2, 1, true), (copy.LostStatus, copy.Withdrawn, copy.NotForLoanStatus, copy.CheckedOut));
    }

    [Fact]
    public async Task Rule_023_11_no_copy_with_the_barcode_is_null()
    {
        using var host = new KohaTestHost(api: Answer(() => Array()));

        Assert.Null(await FindAsync(host, "MO-9"));
    }

    [Theory]
    [InlineData("biblio_id")]
    [InlineData("lost_status")]
    [InlineData("item_id")]
    public async Task A_copy_without_a_value_that_the_rules_read_is_an_invalid_response(string field)
    {
        var item = Item(1012);
        item[field] = null;
        using var host = new KohaTestHost(api: Answer(() => Array(item)));

        Assert.Same(KohaErrorDefinitions.InvalidResponse, (await Assert.ThrowsAsync<KohaFailedException>(() => FindAsync(host, "MO-1012"))).Failure);
    }

    [Fact]
    public async Task Two_copies_with_the_same_barcode_are_an_invalid_response()
    {
        using var host = new KohaTestHost(api: Answer(() => Array(Item(1012), Item(1013))));

        Assert.Same(KohaErrorDefinitions.InvalidResponse, (await Assert.ThrowsAsync<KohaFailedException>(() => FindAsync(host, "MO-1012"))).Failure);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "koha.unavailable")]
    [InlineData(HttpStatusCode.BadRequest, "koha.invalid_response")]
    public async Task Rule_023_9_each_failed_read_of_the_copy_is_translated_as_in_brief_001(HttpStatusCode status, string code)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"Something went wrong"}""")));

        Assert.Equal(code, (await Assert.ThrowsAsync<KohaFailedException>(() => FindAsync(host, "MO-1012"))).Failure.Code);
    }

    [Fact]
    public async Task Rule_023_11_checks_the_copy_in_once_with_only_its_barcode_the_embedded_patron_and_the_confirmation_for_a_copy_not_on_loan()
    {
        using var host = new KohaTestHost(api: Answer(() => Checkin(WaitingHold(), KohaReturns.Message("hold_auto_filled"))));

        await SetAsideAsync(host);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/checkins"), request.Uri);
        Assert.Equal("application/json", request.MediaType);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{"external_id":"MO-1012"}"""), JsonNode.Parse(request.Body!)), request.Body);
        Assert.Equal(["hold.patron"], request.Headers.GetValues("x-koha-embed"));
        Assert.Equal(["not_issued"], request.Headers.GetValues("x-koha-override"));
    }

    [Fact]
    public async Task Rule_023_11_the_messages_of_the_test_koha_set_the_copy_aside_for_the_embedded_patron()
    {
        // The messages of the test Koha (26.11) on 2026-12-26 for a hold placed while its copy was on the shelf.
        using var host = new KohaTestHost(api: Answer(() => Checkin(
            WaitingHold(),
            KohaReturns.Message("hold_found", new JsonObject { ["status"] = "reserved", ["reserve_id"] = 36, ["patron_id"] = 42 }),
            KohaReturns.Message("not_issued"),
            KohaReturns.Message("hold_auto_filled", new JsonObject { ["reserve_id"] = 36 }))));

        var result = await SetAsideAsync(host);

        Assert.True(result.IsSetAside);
        Assert.Equal((42, KohaReturns.PatronCardNumber, KohaReturns.PatronFirstName, "Tan"),
            (result.Patron!.Id.Value, result.Patron.CardNumber, result.Patron.FirstName, result.Patron.LastName));
    }

    [Fact]
    public async Task Rule_023_11_hold_found_with_the_status_waiting_sets_the_copy_aside_and_a_missing_patron_is_null()
    {
        using var host = new KohaTestHost(api: Answer(() => Checkin(
            null,
            KohaReturns.Message("hold_found", new JsonObject { ["status"] = "waiting" }))));

        var result = await SetAsideAsync(host);

        Assert.True(result.IsSetAside);
        Assert.Null(result.Patron);
    }

    [Theory]
    [InlineData("hold_found", "reserved")]
    [InlineData("hold_found", "transferred")]
    [InlineData("hold_auto_fill_failed", null)]
    public async Task Rule_023_11_a_reservation_that_koha_found_and_did_not_fill_is_an_invalid_response_whose_cause_is_logged(string message, string? status)
    {
        var payload = new JsonObject { ["patron_id"] = 9817654, ["error_code"] = "hold_not_found" };
        if (status is not null)
        {
            payload["status"] = status;
        }

        using var host = new KohaTestHost(api: Answer(() => Checkin(null, KohaReturns.Message(message, payload))));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => SetAsideAsync(host));

        Assert.Same(KohaErrorDefinitions.InvalidResponse, failure.Failure);
        Assert.Contains(message, failure.Message, StringComparison.Ordinal);
        Assert.Single(host.Api.Requests);
        Assert.DoesNotContain("9817654", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Rule_023_11_a_check_in_without_a_message_of_a_reservation_is_not_set_aside()
    {
        using var host = new KohaTestHost(api: Answer(() => Checkin(null, KohaReturns.Message("not_issued"))));

        var result = await SetAsideAsync(host);

        Assert.False(result.IsSetAside);
    }

    [Theory]
    [InlineData(HttpStatusCode.PreconditionFailed, """{"error":"Confirmation required","error_code":"confirmation_required","confirms":{"not_issued":1}}""")]
    [InlineData(HttpStatusCode.Forbidden, """{"error":"Checkin blocked","error_code":"checkin_blocked","blockers":{"blocked_lost":1}}""")]
    public async Task Rule_023_11_a_412_or_a_403_checkin_blocked_is_not_set_aside(HttpStatusCode status, string json)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, json)));

        var result = await SetAsideAsync(host);

        Assert.False(result.IsSetAside);
        Assert.Single(host.Api.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, """{"error":"Access forbidden"}""", "koha.authentication_failed")]
    [InlineData(HttpStatusCode.NotFound, """{"error":"Item not found","error_code":"not_found"}""", "koha.invalid_response")]
    [InlineData(HttpStatusCode.Conflict, """{"error":"No barcode","error_code":"item_without_barcode"}""", "koha.invalid_response")]
    [InlineData(HttpStatusCode.InternalServerError, """{"error":"Something went wrong"}""", "koha.unavailable")]
    [InlineData(HttpStatusCode.OK, "[]", "koha.invalid_response")]
    public async Task Rule_023_11_any_other_answer_is_handled_as_in_brief_001_and_not_repeated(HttpStatusCode status, string json, string code)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, json)));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => SetAsideAsync(host));

        Assert.Equal(code, failure.Failure.Code);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_023_9_a_connection_failure_of_the_write_is_unavailable_and_not_repeated()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        Assert.Same(KohaErrorDefinitions.Unavailable, (await Assert.ThrowsAsync<KohaFailedException>(() => SetAsideAsync(host))).Failure);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task The_logs_hold_no_patron_data()
    {
        using var host = new KohaTestHost(api: Answer(() => Checkin(
            WaitingHold(),
            KohaReturns.Message("hold_found", new JsonObject { ["status"] = "reserved", ["patron_id"] = 9817654 }))));

        await Assert.ThrowsAsync<KohaFailedException>(() => SetAsideAsync(host));

        Assert.Contains(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.All(host.Logs.Entries, entry => Assert.DoesNotContain(KohaReturns.PatronFirstName, entry.Message, StringComparison.Ordinal));
        Assert.All(host.Logs.Entries, entry => Assert.DoesNotContain(KohaReturns.PatronCardNumber, entry.Message, StringComparison.Ordinal));
        Assert.All(host.Logs.Entries, entry => Assert.DoesNotContain("9817654", entry.Message, StringComparison.Ordinal));
    }

    /// <summary>The hold that Koha set the copy aside for, with its patron embedded.</summary>
    private static JsonObject WaitingHold()
    {
        var hold = Hold(36, status: "W", priority: 0, itemId: 1012);
        hold["patron"] = KohaReturns.Patron();
        return hold;
    }

    /// <summary>Koha's 200 to <c>addCheckin</c> for a copy that was not on loan: no checkout, with this hold and these messages.</summary>
    private static HttpResponseMessage Checkin(JsonObject? hold, params JsonObject[] messages) =>
        KohaResponses.Json(HttpStatusCode.OK, new JsonObject
        {
            ["checkin_id"] = 49,
            ["checkout_id"] = null,
            ["item_id"] = 1012,
            ["hold_id"] = hold?["hold_id"]?.GetValue<int>(),
            ["hold"] = hold,
            ["messages"] = new JsonArray([.. messages]),
        }.ToJsonString());

    private static Task<CopyOfTitle?> FindAsync(KohaTestHost host, string barcode) =>
        host.Resolve<ISetAsideCopyGateway>()
            .FindCopyAsync(KohaReturns.Barcode(barcode), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static Task<SetAsideCopyGatewayResult> SetAsideAsync(KohaTestHost host) =>
        host.Resolve<ISetAsideCopyGateway>()
            .SetAsideAsync(KohaReturns.Barcode("MO-1012"), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
