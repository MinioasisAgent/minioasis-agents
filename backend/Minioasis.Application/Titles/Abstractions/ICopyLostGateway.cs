using Minioasis.Application.Items.Models;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Results;

namespace Minioasis.Application.Titles.Abstractions;

/// <summary>
/// Reads a copy's status and marks the copy as lost or as found in the library system (brief 031, part 3).
/// Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
/// </summary>
public interface ICopyLostGateway
{
    /// <summary>
    /// Returns the copy's status codes, or the outcome that prevented it. A title that does not exist, and a copy that
    /// does not belong to the title, are not found.
    /// </summary>
    Task<CopyStatusGatewayResult> ReadCopyStatusAsync(TitleId titleId, ItemId copyId, CancellationToken cancellationToken);

    /// <summary>
    /// Sends only the copy's lost status, one time and never again (rule 4): lost when <paramref name="lost"/> is
    /// true, otherwise not lost. Returns the outcome.
    /// </summary>
    Task<SetCopyLostOutcome> SetCopyLostAsync(TitleId titleId, ItemId copyId, bool lost, CancellationToken cancellationToken);
}
