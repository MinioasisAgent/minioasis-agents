using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Shared.Models;

namespace Minioasis.Application.Reservations.Abstractions;

/// <summary>
/// Reads the books ready for pickup from the library system, one page at a time.
/// </summary>
public interface IListReadyReservationsGateway
{
    /// <summary>
    /// Returns the books ready for pickup of <paramref name="page"/>, earliest last day first, in the library system's
    /// order, and the number of all of them, or the outcome that prevented it (brief 023, part 2, step 7; EX-014).
    /// Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<ListReadyReservationsGatewayResult> ListReadyReservationsAsync(ListPage page, CancellationToken cancellationToken);
}
