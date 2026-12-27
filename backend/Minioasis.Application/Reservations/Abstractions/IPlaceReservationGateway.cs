using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Reservations.Abstractions;

/// <summary>
/// The one write of placing a reservation (brief 023, part 3, rules 5 and 6). The reads come from
/// <see cref="ITitleShelfGateway"/>. A failure of Koha is thrown as <see cref="KohaFailedException"/>, and cancellation
/// by the caller as <see cref="OperationCanceledException"/>.
/// </summary>
public interface IPlaceReservationGateway
{
    /// <summary>
    /// Asks the library system once to reserve the title for the patron as a non-priority reservation, without a copy,
    /// dates, or an override (rule 5), and returns the new reservation without its title, or the outcome that prevented
    /// it (rule 6). The write is never repeated (EX-010).
    /// </summary>
    Task<PlaceReservationGatewayResult> PlaceReservationAsync(PatronId patronId, TitleId titleId, CancellationToken cancellationToken);
}
