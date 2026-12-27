using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Reservations.Abstractions;

/// <summary>
/// The two reads of a title that decide whether a copy is on the shelf (brief 023, part 3, rule 10): its copies and its
/// current reservations. Placing a reservation, the list "To fetch from the shelf", Set aside, and the check-out of a
/// spare copy (brief 045, rule 6) use them. A failure of Koha is thrown as <see cref="KohaFailedException"/>, and
/// cancellation by the caller as <see cref="OperationCanceledException"/>.
/// </summary>
public interface ITitleShelfGateway
{
    /// <summary>
    /// Returns every copy of the title and the title itself, or <c>null</c> when the library system holds no such title
    /// (rule 3).
    /// </summary>
    Task<TitleCopies?> ListTitleCopiesAsync(TitleId titleId, CancellationToken cancellationToken);

    /// <summary>
    /// Returns every current reservation of exactly this title, of every patron, without its title or barcode (rules 4
    /// and 11).
    /// </summary>
    Task<IReadOnlyList<StoredReservation>> ListTitleReservationsAsync(TitleId titleId, CancellationToken cancellationToken);
}
