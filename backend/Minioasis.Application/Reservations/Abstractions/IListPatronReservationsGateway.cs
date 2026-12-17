using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Reservations.Abstractions;

/// <summary>
/// Reads a patron's current reservations from the library system.
/// </summary>
public interface IListPatronReservationsGateway
{
    /// <summary>
    /// Returns every current reservation of the patron, with its title and the barcode of its copy, in any order, or
    /// <c>null</c> when the library system holds no such patron. A failure of Koha is thrown as
    /// <see cref="KohaFailedException"/>, and cancellation by the caller as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<IReadOnlyList<StoredReservation>?> ListPatronReservationsAsync(PatronId patronId, CancellationToken cancellationToken);
}
