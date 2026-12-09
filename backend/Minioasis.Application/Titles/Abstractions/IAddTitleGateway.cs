using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Results;

namespace Minioasis.Application.Titles.Abstractions;

/// <summary>
/// Creates a title in the library system.
/// </summary>
public interface IAddTitleGateway
{
    /// <summary>
    /// Sends the title one time and never again (brief 013, rule 9), and returns its number or the outcome that
    /// prevented it. Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<AddTitleGatewayResult> AddTitleAsync(NewTitle title, CancellationToken cancellationToken);
}
