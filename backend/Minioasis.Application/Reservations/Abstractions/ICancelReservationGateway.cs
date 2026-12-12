using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Outcomes;

namespace Minioasis.Application.Reservations.Abstractions;

/// <summary>
/// Cancels a reservation in the library system.
/// </summary>
public interface ICancelReservationGateway
{
    /// <summary>
    /// Asks the library system once to delete the reservation, and returns what happened (brief 023, part 3, rule 7).
    /// The library system checks no ownership, so the caller must have checked it. The write is never repeated
    /// (EX-010). Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<CancelReservationOutcome> CancelReservationAsync(ReservationId reservationId, CancellationToken cancellationToken);
}
