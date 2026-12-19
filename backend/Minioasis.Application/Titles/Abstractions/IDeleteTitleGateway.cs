using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;

namespace Minioasis.Application.Titles.Abstractions;

/// <summary>
/// Deletes a title in the library system.
/// </summary>
public interface IDeleteTitleGateway
{
    /// <summary>
    /// Asks the library system once to delete the title (brief 014, rule 8), and returns the outcome (rule 7). A
    /// failure of Koha is thrown as <see cref="KohaFailedException"/>, and cancellation by the caller as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<DeleteTitleOutcome> DeleteTitleAsync(TitleId titleId, CancellationToken cancellationToken);
}
