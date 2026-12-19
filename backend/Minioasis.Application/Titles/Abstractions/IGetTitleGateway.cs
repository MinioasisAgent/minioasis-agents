using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Titles.Abstractions;

/// <summary>
/// Reads one title and its copies from the library system.
/// </summary>
public interface IGetTitleGateway
{
    /// <summary>
    /// Returns the title and every copy of it, or <c>null</c> when the library system holds no title with this number.
    /// A failure of Koha is thrown as <see cref="KohaFailedException"/>, and cancellation by the caller as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<TitleWithCopies?> GetTitleAsync(TitleId titleId, CancellationToken cancellationToken);
}
