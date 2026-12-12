using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Reservations.Results;

namespace Minioasis.Application.Reservations.Abstractions;

/// <summary>
/// Reads a patron's current reservations from the library system.
/// </summary>
public interface IListPatronReservationsGateway
{
    /// <summary>
    /// Returns every current reservation of the patron, with its title and the barcode of its copy, in any order, or the
    /// outcome that prevented it. Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<ListPatronReservationsGatewayResult> ListPatronReservationsAsync(PatronId patronId, CancellationToken cancellationToken);
}
