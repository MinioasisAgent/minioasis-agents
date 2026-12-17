using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;

namespace Minioasis.Application.Reservations.Abstractions;

/// <summary>
/// Reads the books ready for pickup from the library system, one page at a time.
/// </summary>
public interface IListReadyReservationsGateway
{
    /// <summary>
    /// Returns the books ready for pickup of <paramref name="page"/>, earliest last day first, in the library system's
    /// order, and the number of all of them (brief 023, part 2, step 7; EX-014). A failure of Koha is thrown as
    /// <see cref="KohaFailedException"/>, and cancellation by the caller as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<ListedPage<ReadyReservation>> ListReadyReservationsAsync(ListPage page, CancellationToken cancellationToken);
}
