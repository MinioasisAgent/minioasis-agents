using Microsoft.Extensions.Logging;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Outcomes;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Shared.Errors;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;
using static Minioasis.Koha.Tests.Reservations.TestDoubles.KohaHolds;

namespace Minioasis.Koha.Tests.Reservations.Adapters;

public sealed class KohaPlaceReservationAdapterTests
{
    [Fact]
    public async Task Rule_023_5_sends_only_the_patron_the_title_the_pickup_library_and_non_priority_once_without_an_override()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.Created, Hold(36, priority: 2).ToJsonString())));

        var result = await PlaceAsync(host);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/holds"), request.Uri);
        Assert.Equal("application/json", request.MediaType);
        Assert.True(
            JsonNode.DeepEquals(JsonNode.Parse("""{"patron_id":42,"biblio_id":977,"pickup_library_id":"MAIN","non_priority":true}"""), JsonNode.Parse(request.Body!)),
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
    [InlineData(HttpStatusCode.Forbidden, """{"error":"Access forbidden"}""", "koha.authentication_failed")]
    [InlineData(HttpStatusCode.Conflict, """{"error":"Conflict"}""", "koha.invalid_response")]
    [InlineData(HttpStatusCode.InternalServerError, """{"error":"Something went wrong"}""", "koha.unavailable")]
    [InlineData(HttpStatusCode.BadRequest, """{"error":"Bad request"}""", "koha.invalid_response")]
    public async Task Rule_023_6_any_other_answer_is_handled_as_in_brief_001_and_not_repeated(HttpStatusCode status, string json, string code)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, json)));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => PlaceAsync(host));

        Assert.Equal(code, failure.Failure.Code);
        Assert.Single(host.Api.Requests);
        var logged = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains($"status {(int)status}", logged.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_201_without_a_usable_hold_is_an_invalid_response_whose_log_says_that_the_reservation_is_placed()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.Created, "{}")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => PlaceAsync(host));

        Assert.Same(KohaErrorDefinitions.InvalidResponse, failure.Failure);
        Assert.Contains(host.Logs.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains("The reservation is placed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Rule_023_9_a_connection_failure_of_the_write_is_unavailable_and_not_repeated()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        Assert.Same(KohaErrorDefinitions.Unavailable, (await Assert.ThrowsAsync<KohaFailedException>(() => PlaceAsync(host))).Failure);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task The_logs_hold_no_patron_data_and_no_kohas_answer()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.InternalServerError, """{"error":"Patron 9817654 Mei Ling Tan failed"}""")));

        // The patron id has seven digits because HttpClient logs elapsed times such as "0.0142ms",
        // which a short id like 42 can match by chance.
        await Assert.ThrowsAsync<KohaFailedException>(() => host.Resolve<IPlaceReservationGateway>()
            .PlaceReservationAsync(Patron(9817654), Title(977), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));

        Assert.All(host.Logs.Entries, entry => Assert.DoesNotContain("Mei Ling", entry.Message, StringComparison.Ordinal));
        Assert.All(host.Logs.Entries, entry => Assert.DoesNotContain("9817654", entry.Message, StringComparison.Ordinal));
    }

    private static Task<PlaceReservationGatewayResult> PlaceAsync(KohaTestHost host) =>
        host.Resolve<IPlaceReservationGateway>()
            .PlaceReservationAsync(Patron(42), Title(977), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
