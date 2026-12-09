using Minioasis.Application.Items.Models;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;

namespace Minioasis.Application.Titles.Abstractions;

/// <summary>
/// Changes a copy of a title in the library system.
/// </summary>
public interface IUpdateCopyGateway
{
    /// <summary>
    /// Sends only the barcode and the shelf mark, one time and never again (brief 014, rules 5 and 8), so that the
    /// library system keeps every other value of the copy, and returns the outcome. Cancellation by the caller is
    /// thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<UpdateCopyOutcome> UpdateCopyAsync(
        TitleId titleId,
        ItemId copyId,
        NewCopy copy,
        CancellationToken cancellationToken);
}
