using Minioasis.Application.Notices.Abstractions;
using Minioasis.Application.Notices.Models;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Errors;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Requests;
using Minioasis.Application.Reservations.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Reservations.UseCases;

/// <summary>
/// Cancels a patron's reservation that still waits in the queue (brief 023, part 3, rule 7).
/// </summary>
/// <remarks>
/// Koha checks no ownership when it deletes a reservation, so the patron's own current reservations are read first,
/// and only one of them is cancelled. A reservation whose book is ready for pickup, or is being set aside, is not
/// cancelled (decision 4). The gateway then makes the one write, which is never repeated (part 5; EX-010). After the
/// cancellation, the patron is told, and so are the patrons behind the reservation in the queue, who move up one place
/// (brief 038, step 13; rule 7).
/// </remarks>
public sealed class CancelReservationUseCase(
    IListPatronReservationsGateway patronReservations,
    ICancelReservationGateway cancellations,
    IPatronNoticeGateway notices) : IUseCase<CancelReservationRequest, ReservationCancelledResponse>
{
    public async Task<ApplicationResult<ReservationCancelledResponse>> ExecuteAsync(
        CancelReservationRequest request,
        CancellationToken cancellationToken)
    {
        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier);
        }

        if (!ReservationId.TryCreate(request.ReservationId, out var reservationId))
        {
            return Failure(ReservationErrorDefinitions.InvalidIdentifier);
        }

        var current = await patronReservations.ListPatronReservationsAsync(patronId, cancellationToken);
        if (current is null)
        {
            return Failure(PatronErrorDefinitions.NotFound, ReservationRules.PatronMetadata(patronId));
        }

        var reservation = current.FirstOrDefault(
            candidate => candidate.Id == reservationId && candidate.PatronId == patronId);
        if (reservation is null)
        {
            return Failure(ReservationErrorDefinitions.NotFound);
        }

        // Rule 7: a reservation still waits in the queue when the library system gives it no status.
        if (reservation.Status is not null)
        {
            return Failure(ReservationErrorDefinitions.ReadyForPickup);
        }

        if (!await cancellations.CancelReservationAsync(reservationId, cancellationToken))
        {
            return Failure(ReservationErrorDefinitions.NotFound);
        }

        List<PatronNotice> cancelled = [new PatronNotice.ReservationCancelled(patronId, reservation.Title)];
        if (reservation.TitleId is { } titleNumber && TitleId.TryCreate(titleNumber, out var titleId))
        {
            cancelled.Add(new PatronNotice.QueueMoved(titleId, reservation.Title, FromPlace: reservation.Priority, ToPlace: null));
        }

        notices.Send(cancelled);
        return ApplicationResult<ReservationCancelledResponse>.Success(new ReservationCancelledResponse(reservationId.ToString()));
    }

    private static ApplicationResult<ReservationCancelledResponse> Failure(ApplicationErrorDefinition definition) =>
        Failure(definition, ReservationRules.NoMetadata);

    private static ApplicationResult<ReservationCancelledResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<ReservationCancelledResponse>.Failure(new ApplicationError(definition, metadata));
}
