using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Titles.Abstractions;

/// <summary>
/// Reads one page of the titles that the library system holds, in one read.
/// </summary>
public interface ISearchTitlesGateway
{
    /// <summary>
    /// Returns the titles of <paramref name="page"/> among those that match every word of <paramref name="search"/>, or
    /// among every title when the search has no words. The library system filters and orders them itself, highest
    /// number first, so that each page continues the previous one. Otherwise returns the outcome that prevented it.
    /// Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<ListGatewayResult<FoundTitle>> SearchTitlesAsync(TitleSearch search, ListPage page, CancellationToken cancellationToken);
}
