using Minioasis.Application.Items.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;

namespace Minioasis.Application.Titles.Abstractions;

/// <summary>
/// Reads and changes a copy of a title in the library system. A failure of Koha is thrown as
/// <see cref="KohaFailedException"/>, and cancellation by the caller as <see cref="OperationCanceledException"/>.
/// </summary>
public interface IUpdateCopyGateway
{
    /// <summary>
    /// Returns the source that the copy holds now, or <c>null</c> when the copy is not found (brief 026, part 3). A
    /// copy that does not belong to the title is not found.
    /// </summary>
    Task<CopySource?> ReadCopySourceAsync(
        TitleId titleId,
        ItemId copyId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Sends only the barcode, the shelf mark, the source, and the price, one time and never again (brief 014, rules 5
    /// and 8; brief 026, rule 5; brief 031, rule 1), so that the library system keeps every other value of the copy. A
    /// copy without a source or a price is sent with none, so that the library system clears it.
    /// </summary>
    Task<UpdateCopyOutcome> UpdateCopyAsync(
        TitleId titleId,
        ItemId copyId,
        NewCopy copy,
        CancellationToken cancellationToken);
}
