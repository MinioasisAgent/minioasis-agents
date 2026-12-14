using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Errors;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Outcomes;
using Minioasis.Application.Reservations.Requests;
using Minioasis.Application.Reservations.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Reservations.UseCases;

/// <summary>
/// Cancels a patron's reservation that still waits in the queue (brief 023, part 3, rule 7).
/// </summary>
/// <remarks>
/// Koha checks no ownership when it deletes a reservation, so the patron's own current reservations are read first,
/// and only one of them is cancelled. A reservation whose book is ready for pickup, or is being set aside, is not
/// cancelled (decision 4). The gateway then makes the one write, which is never repeated (part 5; EX-010).
/// </remarks>
public sealed class CancelReservationUseCase(
    IListPatronReservationsGateway patronReservations,
    ICancelReservationGateway cancellations) : IUseCase<CancelReservationRequest, ReservationCancelledResponse>
{
    public async Task<ApplicationResult<ReservationCancelledResponse>> ExecuteAsync(
        CancelReservationRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier);
        }

        if (!ReservationId.TryCreate(request.ReservationId, out var reservationId))
        {
            return Failure(ReservationErrorDefinitions.InvalidIdentifier);
        }

        var current = await patronReservations.ListPatronReservationsAsync(patronId, cancellationToken);
        if (!current.IsListed)
        {
            return current.Outcome switch
            {
                ListPatronReservationsOutcome.PatronNotFound => Failure(PatronErrorDefinitions.NotFound, ReservationRules.PatronMetadata(patronId)),
                ListPatronReservationsOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed),
                ListPatronReservationsOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse),
                ListPatronReservationsOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable),
                _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {current.Outcome}."),
            };
        }

        var reservation = current.Reservations.FirstOrDefault(
            candidate => candidate.Id == reservationId && candidate.PatronId == patronId);
        if (reservation is null)
        {
            return Failure(ReservationErrorDefinitions.NotFound);
        }

        if (!ReservationRules.IsQueued(reservation))
        {
            return Failure(ReservationErrorDefinitions.ReadyForPickup);
        }

        var cancelled = await cancellations.CancelReservationAsync(reservationId, cancellationToken);
        return cancelled switch
        {
            CancelReservationOutcome.Cancelled => ApplicationResult<ReservationCancelledResponse>.Success(
                new ReservationCancelledResponse(reservationId.ToString())),
            CancelReservationOutcome.NotFound => Failure(ReservationErrorDefinitions.NotFound),
            CancelReservationOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed),
            CancelReservationOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse),
            CancelReservationOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable),
            _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {cancelled}."),
        };
    }

    private static ApplicationResult<ReservationCancelledResponse> Failure(ApplicationErrorDefinition definition) =>
        Failure(definition, ReservationRules.NoMetadata);

    private static ApplicationResult<ReservationCancelledResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<ReservationCancelledResponse>.Failure(new ApplicationError(definition, ReservationOperationNames.Cancel, metadata));
}
