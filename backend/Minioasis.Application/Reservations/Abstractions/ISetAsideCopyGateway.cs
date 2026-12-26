using Minioasis.Application.Loans.Models;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Reservations.Abstractions;

/// <summary>
/// The read of the copy and the one write of Set aside (brief 023, part 3, rule 11). The reservations of the copy's title
/// come from <see cref="ITitleShelfGateway"/>. A failure of Koha is thrown as <see cref="KohaFailedException"/>, and
/// cancellation by the caller as <see cref="OperationCanceledException"/>.
/// </summary>
public interface ISetAsideCopyGateway
{
    /// <summary>
    /// Returns the copy whose barcode is exactly this one, as brief 007, rule 3, matches it, with its title, or
    /// <c>null</c> when no copy has it.
    /// </summary>
    Task<CopyOfTitle?> FindCopyAsync(Barcode barcode, CancellationToken cancellationToken);

    /// <summary>
    /// Asks the library system once to check the copy in with the confirmation for a copy that is not on loan, which
    /// sets it aside for the first reservation of its title, and returns whether it did, with the patron. A check-in
    /// that found no reservation, and a refused check-in, are <see cref="SetAsideCopyGatewayResult.NotSetAside"/>. A
    /// reservation that the library system found and did not fill is a failure of Koha. The write is never repeated
    /// (EX-010).
    /// </summary>
    Task<SetAsideCopyGatewayResult> SetAsideAsync(Barcode barcode, CancellationToken cancellationToken);
}
