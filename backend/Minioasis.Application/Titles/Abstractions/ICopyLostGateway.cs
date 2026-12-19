using Minioasis.Application.Items.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Titles.Abstractions;

/// <summary>
/// Reads a copy's status and marks the copy as lost or as found in the library system (brief 031, part 3). A failure of
/// Koha is thrown as <see cref="KohaFailedException"/>, and cancellation by the caller as
/// <see cref="OperationCanceledException"/>.
/// </summary>
public interface ICopyLostGateway
{
    /// <summary>
    /// Returns the copy's status codes, or <c>null</c> when the copy is not found. A title that does not exist, and a
    /// copy that does not belong to the title, are not found.
    /// </summary>
    Task<IReadOnlyList<string>?> ReadCopyStatusAsync(TitleId titleId, ItemId copyId, CancellationToken cancellationToken);

    /// <summary>
    /// Sends only the copy's lost status, one time and never again (rule 4): lost when <paramref name="lost"/> is true,
    /// otherwise not lost. Returns <c>false</c> when the title has no copy with this number.
    /// </summary>
    Task<bool> SetCopyLostAsync(TitleId titleId, ItemId copyId, bool lost, CancellationToken cancellationToken);
}
