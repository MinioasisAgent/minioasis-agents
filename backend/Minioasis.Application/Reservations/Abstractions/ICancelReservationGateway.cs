using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Reservations.Abstractions;

/// <summary>
/// Cancels a reservation in the library system.
/// </summary>
public interface ICancelReservationGateway
{
    /// <summary>
    /// Asks the library system once to delete the reservation, and returns whether it deleted it; false means that the
    /// library system holds no such reservation (brief 023, part 3, rule 7). The library system checks no ownership, so
    /// the caller must have checked it. The write is never repeated (EX-010). A failure of Koha is thrown as
    /// <see cref="KohaFailedException"/>, and cancellation by the caller as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<bool> CancelReservationAsync(ReservationId reservationId, CancellationToken cancellationToken);
}
