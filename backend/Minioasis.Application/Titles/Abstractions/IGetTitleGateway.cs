using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Results;

namespace Minioasis.Application.Titles.Abstractions;

/// <summary>
/// Reads one title and its copies from the library system.
/// </summary>
public interface IGetTitleGateway
{
    /// <summary>
    /// Returns the title and every copy of it, or the outcome that prevented it. Cancellation by the caller is thrown
    /// as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<GetTitleGatewayResult> GetTitleAsync(TitleId titleId, CancellationToken cancellationToken);
}
