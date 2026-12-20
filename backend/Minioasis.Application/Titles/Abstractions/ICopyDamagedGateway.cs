using Minioasis.Application.Items.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Titles.Abstractions;

/// <summary>
/// Reads whether a copy is damaged, and clears the mark, in the library system (brief 044, <c>markCopyRepaired</c>). A
/// failure of Koha is thrown as <see cref="KohaFailedException"/>, and cancellation by the caller as
/// <see cref="OperationCanceledException"/>.
/// </summary>
public interface ICopyDamagedGateway
{
    /// <summary>
    /// Returns whether the library system holds the copy as damaged, or <c>null</c> when the copy is not found. A title
    /// that does not exist, and a copy that does not belong to the title, are not found.
    /// </summary>
    Task<bool?> IsCopyDamagedAsync(TitleId titleId, ItemId copyId, CancellationToken cancellationToken);

    /// <summary>
    /// Clears only the copy's damaged mark, one time and never again (EX-010). Returns <c>false</c> when the title has no
    /// copy with this number.
    /// </summary>
    Task<bool> ClearCopyDamagedAsync(TitleId titleId, ItemId copyId, CancellationToken cancellationToken);
}
