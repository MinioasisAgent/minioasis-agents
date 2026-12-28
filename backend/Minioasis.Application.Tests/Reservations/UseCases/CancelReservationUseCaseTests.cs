using Minioasis.Application.Notices.Models;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Requests;
using Minioasis.Application.Reservations.Responses;
using Minioasis.Application.Reservations.UseCases;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Reservations.TestDoubles;
using Minioasis.Application.Tests.Shared.TestDoubles;
using Minioasis.Application.Titles.Models;
using Xunit;

namespace Minioasis.Application.Tests.Reservations.UseCases;

public sealed class CancelReservationUseCaseTests
{
    [Fact]
    public async Task Rule_023_7_cancels_a_queued_reservation_of_the_patron()
    {
        var reservations = Listed(ReservationRecords.Reservation(36), ReservationRecords.Reservation(37, priority: 3));
        var cancellations = new FakeCancelReservationGateway();

        var result = await ExecuteAsync(reservations, cancellations, "42", "37");

        Assert.True(result.IsSuccess);
        Assert.Equal(new ReservationCancelledResponse("37"), result.Value);
        Assert.Equal(42, reservations.LastPatronId!.Value);
        Assert.Equal(37, cancellations.LastReservationId!.Value);
    }

    [Fact]
    public async Task Rule_023_7_a_reservation_that_the_patron_does_not_hold_is_not_found_and_nothing_is_written()
    {
        var cancellations = new FakeCancelReservationGateway();

        var result = await ExecuteAsync(Listed(ReservationRecords.Reservation(36)), cancellations, "42", "38");

        Assert.Equal("reservations.not_found", result.Error!.Definition.Code);
        Assert.Equal(0, cancellations.Calls);
    }

    [Fact]
    public async Task Rule_023_7_another_patrons_reservation_is_not_found_and_nothing_is_written()
    {
        // Koha's read of patron 42 never gives another patron's hold; the check stands even if it did.
        var cancellations = new FakeCancelReservationGateway();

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
        var cancellations = new FakeCancelReservationGateway();

        var result = await ExecuteAsync(Listed(ReservationRecords.Reservation(36, status: status)), cancellations, "42", "36");

        Assert.Equal("reservations.ready_for_pickup", result.Error!.Definition.Code);
        Assert.Equal(0, cancellations.Calls);
    }

    [Fact]
    public async Task Rules_023_7_and_9_a_reservation_that_kohas_delete_does_not_find_is_not_found()
    {
        var cancellations = new FakeCancelReservationGateway(found: false);

        var result = await ExecuteAsync(Listed(ReservationRecords.Reservation(36)), cancellations, "42", "36");

        Assert.Equal("reservations.not_found", result.Error!.Definition.Code);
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
        var cancellations = new FakeCancelReservationGateway();

        var result = await ExecuteAsync(reservations, cancellations, patronId, reservationId);

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal(0, reservations.Calls);
        Assert.Equal(0, cancellations.Calls);
    }

    [Fact]
    public async Task A_patron_that_is_not_found_has_no_reservation_cancelled()
    {
        var cancellations = new FakeCancelReservationGateway();

        var result = await ExecuteAsync(new FakeListPatronReservationsGateway(null), cancellations, "42", "36");

        Assert.Equal("patrons.not_found", result.Error!.Definition.Code);
        Assert.Equal(0, cancellations.Calls);
    }

    [Fact]
    public async Task Brief_038_step_13_the_patron_is_told_and_the_places_behind_the_cancelled_reservation_move_up()
    {
        var notices = new RecordingPatronNoticeGateway();

        await ExecuteAsync(Listed(ReservationRecords.Reservation(37, priority: 3)), new FakeCancelReservationGateway(), "42", "37", notices);

        var title = TitleId.TryCreate(977, out var titleId) ? titleId : throw new InvalidOperationException();
        Assert.Equal(
            [
                new PatronNotice.ReservationCancelled(ReservationRecords.Patron(42), "The Little Prince"),
                new PatronNotice.QueueMoved(title, "The Little Prince", FromPlace: 3, ToPlace: null),
            ],
            Assert.Single(notices.Actions));
    }

    [Fact]
    public async Task Brief_038_step_13_a_cancellation_that_found_nothing_sends_no_notice()
    {
        var notices = new RecordingPatronNoticeGateway();

        await ExecuteAsync(Listed(ReservationRecords.Reservation(37)), new FakeCancelReservationGateway(found: false), "42", "37", notices);

        Assert.Empty(notices.Actions);
    }

    private static FakeListPatronReservationsGateway Listed(params StoredReservation[] reservations) =>
        new(reservations);

    private static Task<ApplicationResult<ReservationCancelledResponse>> ExecuteAsync(
        FakeListPatronReservationsGateway reservations,
        FakeCancelReservationGateway cancellations,
        string patronId,
        string reservationId,
        RecordingPatronNoticeGateway? notices = null) =>
        new CancelReservationUseCase(reservations, cancellations, notices ?? new RecordingPatronNoticeGateway())
            .ExecuteAsync(new CancelReservationRequest(patronId, reservationId), TestContext.Current.CancellationToken);
}
