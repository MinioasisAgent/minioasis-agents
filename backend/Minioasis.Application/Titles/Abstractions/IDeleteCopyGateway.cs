using Minioasis.Application.Items.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Outcomes;

namespace Minioasis.Application.Titles.Abstractions;

/// <summary>
/// Deletes a copy in the library system.
/// </summary>
public interface IDeleteCopyGateway
{
    /// <summary>
    /// Asks the library system once to delete the copy (brief 014, rule 8), and returns the outcome, including the
    /// reason of a refusal (rule 6). A failure of Koha is thrown as <see cref="KohaFailedException"/>, and cancellation
    /// by the caller as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<DeleteCopyOutcome> DeleteCopyAsync(ItemId copyId, CancellationToken cancellationToken);
}
