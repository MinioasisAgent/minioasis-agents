using Microsoft.Extensions.Logging;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Outcomes;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;
using static Minioasis.Koha.Tests.Reservations.TestDoubles.KohaHolds;

namespace Minioasis.Koha.Tests.Reservations.Adapters;

public sealed class KohaPlaceReservationAdapterTests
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
    public async Task Rules_023_3_and_4_reads_each_copys_statuses_and_whether_it_is_on_loan_and_the_title()
    {
        using var host = new KohaTestHost(api: Answer(() => Array(
            Item(1010, checkedOutDate: "2026-12-11"),
            Item(1011, lost: 1, withdrawn: 2, notForLoan: -1))));

        var result = await CopiesAsync(host, 977);

        Assert.True(result.IsListed);
        Assert.Equal("The Little Prince", result.Title);
        Assert.Equal(
            [(1010, 0, 0, 0, true), (1011, 1, 2, -1, false)],
            result.Copies.Select(copy => (copy.ItemId.Value, copy.LostStatus, copy.Withdrawn, copy.NotForLoanStatus, copy.CheckedOut)));
    }

    [Fact]
    public async Task A_title_without_copies_has_no_copies_and_no_title()
    {
        using var host = new KohaTestHost(api: Answer(() => Array()));

        var result = await CopiesAsync(host, 977);

        Assert.True(result.IsListed);
        Assert.Null(result.Title);
        Assert.Empty(result.Copies);
    }

    [Fact]
    public async Task Rule_023_3_a_404_not_found_is_a_title_that_koha_does_not_have()
    {
        using var host = new KohaTestHost(api: Answer(() =>
            KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Bibliographic record not found","error_code":"not_found"}""")));

        var result = await CopiesAsync(host, 999999);

        Assert.Equal(ListTitleCopiesOutcome.TitleNotFound, result.Outcome);
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Theory]
    [InlineData("lost_status")]
    [InlineData("withdrawn")]
    [InlineData("not_for_loan_status")]
    [InlineData("item_id")]
    public async Task A_copy_without_a_whole_number_that_the_rules_read_is_an_invalid_response(string field)
    {
        var item = Item(1010);
        item[field] = null;
        using var host = new KohaTestHost(api: Answer(() => Array(item)));

        var result = await CopiesAsync(host, 977);

        Assert.Equal(ListTitleCopiesOutcome.InvalidResponse, result.Outcome);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, ListTitleCopiesOutcome.Unavailable)]
    [InlineData(HttpStatusCode.Forbidden, ListTitleCopiesOutcome.AuthenticationFailed)]
    [InlineData(HttpStatusCode.NotFound, ListTitleCopiesOutcome.InvalidResponse)]
    public async Task Rule_023_9_each_failed_read_of_the_copies_is_translated_as_in_brief_001(HttpStatusCode status, ListTitleCopiesOutcome outcome)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"Something went wrong"}""")));

        Assert.Equal(outcome, (await CopiesAsync(host, 977)).Outcome);
    }

    [Fact]
    public async Task Rule_023_4_asks_for_every_current_hold_of_the_title_and_reads_the_copy_each_names()
    {
        using var host = new KohaTestHost(api: Answer(() => Array(Hold(36, patronId: 7, status: "W", priority: 0, itemId: 1010), Hold(37))));

        var result = await HoldsAsync(host, 977);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(new Uri("https://koha.test/api/v1/holds?biblio_id=977&_per_page=-1"), request.Uri);
        Assert.True(result.IsListed);
        Assert.Equal([(7, (int?)1010), (42, (int?)null)], result.Entries.Select(hold => (hold.PatronId.Value, hold.ItemId)));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, ListOutcome.Unavailable)]
    [InlineData(HttpStatusCode.Unauthorized, ListOutcome.AuthenticationFailed)]
    [InlineData(HttpStatusCode.BadRequest, ListOutcome.InvalidResponse)]
    public async Task Rule_023_9_each_failed_read_of_the_titles_holds_is_translated_as_in_brief_001(HttpStatusCode status, ListOutcome outcome)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"Something went wrong"}""")));

        Assert.Equal(outcome, (await HoldsAsync(host, 977)).Outcome);
    }

    [Fact]
    public async Task A_hold_of_the_title_that_cannot_be_read_is_an_invalid_response()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, """[{"hold_id":36}]""")));

        Assert.Equal(ListOutcome.InvalidResponse, (await HoldsAsync(host, 977)).Outcome);
    }

    [Fact]
    public async Task Rule_023_5_sends_only_the_patron_the_title_and_the_pickup_library_once_without_an_override()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.Created, Hold(36, priority: 2).ToJsonString())));

        var result = await PlaceAsync(host);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/holds"), request.Uri);
        Assert.Equal("application/json", request.MediaType);
        Assert.True(
            JsonNode.DeepEquals(JsonNode.Parse("""{"patron_id":42,"biblio_id":977,"pickup_library_id":"MAIN"}"""), JsonNode.Parse(request.Body!)),
            request.Body);
        Assert.False(request.Headers.Contains("x-koha-override"));
        Assert.True(result.IsPlaced);
        Assert.Equal((36, 42, 2, (string?)null), (result.Reservation.Id.Value, result.Reservation.PatronId.Value, result.Reservation.Priority, result.Reservation.Status));
    }

    [Theory]
    [InlineData("expired", PlaceReservationOutcome.PatronExpired)]
    [InlineData("hold_limit", PlaceReservationOutcome.LimitReached)]
    [InlineData("tooManyReserves", PlaceReservationOutcome.LimitReached)]
    [InlineData("tooManyReservesToday", PlaceReservationOutcome.LimitReached)]
    [InlineData("noReservesAllowed", PlaceReservationOutcome.LimitReached)]
    [InlineData("tooManyHoldsForThisRecord", PlaceReservationOutcome.AlreadyReserved)]
    [InlineData("itemAlreadyOnHold", PlaceReservationOutcome.AlreadyReserved)]
    [InlineData("debt_limit", PlaceReservationOutcome.PatronOwes)]
    [InlineData("restricted", PlaceReservationOutcome.PatronBlocked)]
    [InlineData("card_lost", PlaceReservationOutcome.PatronBlocked)]
    [InlineData("bad_address", PlaceReservationOutcome.PatronBlocked)]
    public async Task Rule_023_6_a_403_whose_error_ends_in_a_reason_gives_the_row_that_names_it(string reason, PlaceReservationOutcome outcome)
    {
        // The text of the test Koha (26.11) on 2026-12-11 for a refused hold.
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.Forbidden, $$"""{"error":"Hold cannot be placed. Reason: {{reason}}"}""", KohaResponses.Utf8WithoutHyphen)));

        var result = await PlaceAsync(host);

        Assert.Equal(outcome, result.Outcome);
        Assert.Single(host.Api.Requests);
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Theory]
    [InlineData("expired", PlaceReservationOutcome.PatronExpired)]
    [InlineData("hold_limit", PlaceReservationOutcome.LimitReached)]
    [InlineData("debt_limit", PlaceReservationOutcome.PatronOwes)]
    [InlineData("bad_address", PlaceReservationOutcome.PatronBlocked)]
    public async Task Rule_023_6_a_409_with_an_error_code_gives_the_row_that_names_it(string code, PlaceReservationOutcome outcome)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.Conflict, $$"""{"error":"Patron cannot place holds","error_code":"{{code}}"}""")));

        Assert.Equal(outcome, (await PlaceAsync(host)).Outcome);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, """{"error":"Hold cannot be placed. Reason: ageRestricted"}""", "ageRestricted")]
    [InlineData(HttpStatusCode.Conflict, """{"error":"Something","error_code":"pickupNotInHoldGroup"}""", "pickupNotInHoldGroup")]
    public async Task Rule_023_6_any_other_code_or_status_is_a_refusal_with_it_as_the_reason(HttpStatusCode status, string json, string reason)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, json)));

        var result = await PlaceAsync(host);

        Assert.Equal(PlaceReservationOutcome.Refused, result.Outcome);
        Assert.Equal(reason, result.Reason);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, """{"error":"Access forbidden"}""", PlaceReservationOutcome.AuthenticationFailed)]
    [InlineData(HttpStatusCode.Conflict, """{"error":"Conflict"}""", PlaceReservationOutcome.InvalidResponse)]
    [InlineData(HttpStatusCode.InternalServerError, """{"error":"Something went wrong"}""", PlaceReservationOutcome.Unavailable)]
    [InlineData(HttpStatusCode.BadRequest, """{"error":"Bad request"}""", PlaceReservationOutcome.InvalidResponse)]
    public async Task Rule_023_6_any_other_answer_is_handled_as_in_brief_001_and_not_repeated(HttpStatusCode status, string json, PlaceReservationOutcome outcome)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, json)));

        var result = await PlaceAsync(host);

        Assert.Equal(outcome, result.Outcome);
        Assert.Single(host.Api.Requests);
        var logged = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Equal((int)status, logged.Values["KohaStatus"]);
    }

    [Fact]
    public async Task A_201_without_a_usable_hold_is_an_invalid_response_whose_log_says_that_the_reservation_is_placed()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.Created, "{}")));

        var result = await PlaceAsync(host);

        Assert.Equal(PlaceReservationOutcome.InvalidResponse, result.Outcome);
        Assert.Contains(host.Logs.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains("The reservation is placed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Rule_023_9_a_connection_failure_of_the_write_is_unavailable_and_not_repeated()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        Assert.Equal(PlaceReservationOutcome.Unavailable, (await PlaceAsync(host)).Outcome);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_023_9_the_deadline_expiring_during_the_write_is_unavailable()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return Array();
        });

        var pending = host.Resolve<IPlaceReservationGateway>().PlaceReservationAsync(Patron(42), Title(977), CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var result = await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
        Assert.Equal(PlaceReservationOutcome.Unavailable, result.Outcome);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task The_logs_hold_no_patron_data_and_no_kohas_answer()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.InternalServerError, """{"error":"Patron 9817654 Mei Ling Tan failed"}""")));

        // The patron id has seven digits because HttpClient logs elapsed times such as "0.0142ms",
        // which a short id like 42 can match by chance.
        await host.Resolve<IPlaceReservationGateway>()
            .PlaceReservationAsync(Patron(9817654), Title(977), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

        Assert.All(host.Logs.Entries, entry => Assert.DoesNotContain("Mei Ling", entry.Message, StringComparison.Ordinal));
        Assert.All(host.Logs.Entries, entry => Assert.DoesNotContain("9817654", entry.Message, StringComparison.Ordinal));
    }

    private static Task<ListTitleCopiesGatewayResult> CopiesAsync(KohaTestHost host, int titleId) =>
        host.Resolve<IPlaceReservationGateway>()
            .ListTitleCopiesAsync(Title(titleId), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static Task<ListGatewayResult<StoredReservation>> HoldsAsync(KohaTestHost host, int titleId) =>
        host.Resolve<IPlaceReservationGateway>()
            .ListTitleReservationsAsync(Title(titleId), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static Task<PlaceReservationGatewayResult> PlaceAsync(KohaTestHost host) =>
        host.Resolve<IPlaceReservationGateway>()
            .PlaceReservationAsync(Patron(42), Title(977), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
