using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Reservations.Abstractions;

/// <summary>
/// What placing a reservation needs from the library system: the two reads that the rules of brief 023, part 3, judge,
/// and the one write. A failure of Koha is thrown as <see cref="KohaFailedException"/>, and cancellation by the caller
/// as <see cref="OperationCanceledException"/>.
/// </summary>
public interface IPlaceReservationGateway
{
    /// <summary>
    /// Returns every copy of the title and the title itself, or <c>null</c> when the library system holds no such title
    /// (rule 3).
    /// </summary>
    Task<TitleCopies?> ListTitleCopiesAsync(TitleId titleId, CancellationToken cancellationToken);

    /// <summary>
    /// Returns every current reservation of the title, of every patron, without its title or barcode (rule 4).
    /// </summary>
    Task<IReadOnlyList<StoredReservation>> ListTitleReservationsAsync(TitleId titleId, CancellationToken cancellationToken);

    /// <summary>
    /// Asks the library system once to reserve the title for the patron, without a copy, dates, or an override (rule
    /// 5), and returns the new reservation without its title, or the outcome that prevented it (rule 6). The write is
    /// never repeated (EX-010).
    /// </summary>
    Task<PlaceReservationGatewayResult> PlaceReservationAsync(PatronId patronId, TitleId titleId, CancellationToken cancellationToken);
}
