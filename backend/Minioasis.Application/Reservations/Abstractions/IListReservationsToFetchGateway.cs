using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Reservations.Abstractions;

/// <summary>
/// Reads every current reservation of the library system, for the list "To fetch from the shelf" (brief 023, part 3,
/// rule 10) and for the number of copies on the shelf in the titles list (brief 010, part 3, rule 7).
/// </summary>
public interface IListReservationsToFetchGateway
{
    /// <summary>
    /// Returns every current reservation, of every title and patron, with its title and its patron, in any order. A
    /// failure of Koha is thrown as <see cref="KohaFailedException"/>, and cancellation by the caller as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<IReadOnlyList<ReservationWithPatron>> ListReservationsAsync(CancellationToken cancellationToken);
}
