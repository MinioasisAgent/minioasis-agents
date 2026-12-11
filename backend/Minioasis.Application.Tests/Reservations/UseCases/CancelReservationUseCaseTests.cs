using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Outcomes;
using Minioasis.Application.Reservations.Requests;
using Minioasis.Application.Reservations.Responses;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Reservations.UseCases;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Reservations.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Reservations.UseCases;

public sealed class CancelReservationUseCaseTests
{
    [Fact]
    public async Task Rule_023_7_cancels_a_queued_reservation_of_the_patron()
    {
        var reservations = Listed(ReservationRecords.Reservation(36), ReservationRecords.Reservation(37, priority: 3));
        var cancellations = new FakeCancelReservationGateway(CancelReservationOutcome.Cancelled);

        var result = await ExecuteAsync(reservations, cancellations, "42", "37");

        Assert.True(result.IsSuccess);
        Assert.Equal(new ReservationCancelledResponse("37"), result.Value);
        Assert.Equal(42, reservations.LastPatronId!.Value);
        Assert.Equal(37, cancellations.LastReservationId!.Value);
    }

    [Fact]
    public async Task Rule_023_7_a_reservation_that_the_patron_does_not_hold_is_not_found_and_nothing_is_written()
    {
        var cancellations = new FakeCancelReservationGateway(CancelReservationOutcome.Cancelled);

        var result = await ExecuteAsync(Listed(ReservationRecords.Reservation(36)), cancellations, "42", "38");

        Assert.Equal("reservations.not_found", result.Error!.Definition.Code);
        Assert.Equal("reservations.cancel", result.Error.Operation);
        Assert.Equal(0, cancellations.Calls);
    }

    [Fact]
    public async Task Rule_023_7_another_patrons_reservation_is_not_found_and_nothing_is_written()
    {
        // Koha's read of patron 42 never gives another patron's hold; the check stands even if it did.
        var cancellations = new FakeCancelReservationGateway(CancelReservationOutcome.Cancelled);

        var result = await ExecuteAsync(Listed(ReservationRecords.Reservation(36, patronId: 7)), cancellations, "42", "36");

        Assert.Equal("reservations.not_found", result.Error!.Definition.Code);
        Assert.Equal(0, cancellations.Calls);
    }

    [Theory]
    [InlineData("W")]
    [InlineData("T")]
    [InlineData("P")]
    public async Task Rule_023_7_a_reservation_with_any_status_is_not_cancelled(string status)
    {
        var cancellations = new FakeCancelReservationGateway(CancelReservationOutcome.Cancelled);

        var result = await ExecuteAsync(Listed(ReservationRecords.Reservation(36, status: status)), cancellations, "42", "36");

        Assert.Equal("reservations.ready_for_pickup", result.Error!.Definition.Code);
        Assert.Equal(0, cancellations.Calls);
    }

    [Theory]
    [InlineData(CancelReservationOutcome.NotFound, "reservations.not_found")]
    [InlineData(CancelReservationOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(CancelReservationOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(CancelReservationOutcome.Unavailable, "koha.unavailable")]
    public async Task Rules_023_7_and_9_each_answer_of_kohas_delete_gives_its_error(CancelReservationOutcome outcome, string code)
    {
        var cancellations = new FakeCancelReservationGateway(outcome);

        var result = await ExecuteAsync(Listed(ReservationRecords.Reservation(36)), cancellations, "42", "36");

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal(1, cancellations.Calls);
    }

    [Theory]
    [InlineData("0", "36", "patrons.invalid_identifier")]
    [InlineData("42", "0", "reservations.invalid_identifier")]
    [InlineData("42", "036", "reservations.invalid_identifier")]
    [InlineData("42", "x", "reservations.invalid_identifier")]
    public async Task Rule_023_1_refuses_an_invalid_identifier_without_calling_koha(string patronId, string reservationId, string code)
    {
        var reservations = Listed(ReservationRecords.Reservation(36));
        var cancellations = new FakeCancelReservationGateway(CancelReservationOutcome.Cancelled);

        var result = await ExecuteAsync(reservations, cancellations, patronId, reservationId);

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal(0, reservations.Calls);
        Assert.Equal(0, cancellations.Calls);
    }

    [Theory]
    [InlineData(ListPatronReservationsOutcome.PatronNotFound, "patrons.not_found")]
    [InlineData(ListPatronReservationsOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListPatronReservationsOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListPatronReservationsOutcome.Unavailable, "koha.unavailable")]
    public async Task A_failed_read_of_the_patrons_reservations_writes_nothing(ListPatronReservationsOutcome outcome, string code)
    {
        var cancellations = new FakeCancelReservationGateway(CancelReservationOutcome.Cancelled);

        var result = await ExecuteAsync(
            new FakeListPatronReservationsGateway(ListPatronReservationsGatewayResult.Failed(outcome)), cancellations, "42", "36");

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal(0, cancellations.Calls);
    }

    private static FakeListPatronReservationsGateway Listed(params StoredReservation[] reservations) =>
        new(ListPatronReservationsGatewayResult.Listed(reservations));

    private static Task<ApplicationResult<ReservationCancelledResponse>> ExecuteAsync(
        FakeListPatronReservationsGateway reservations,
        FakeCancelReservationGateway cancellations,
        string patronId,
        string reservationId) =>
        new CancelReservationUseCase(reservations, cancellations)
            .ExecuteAsync(new CancelReservationRequest(patronId, reservationId), TestContext.Current.CancellationToken);
}
