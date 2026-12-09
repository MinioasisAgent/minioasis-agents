using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Titles.Abstractions;

/// <summary>
/// Reads the titles that the library system added last.
/// </summary>
public interface IListRecentTitlesGateway
{
    /// <summary>
    /// Returns at most <paramref name="count"/> titles with the highest numbers, or the outcome that prevented it.
    /// Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<ListGatewayResult<RecentTitle>> ListRecentTitlesAsync(int count, CancellationToken cancellationToken);
}
