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

    /// <summary>
    /// Returns the titles of <paramref name="page"/> among those that meet every filled field of
    /// <paramref name="search"/> (brief 025, part 3, rules 1, 2, and 6), in the same order as the other overload. Each
    /// title comes with all of its copies, also when a copy field is filled (rule 5). The search is not
    /// <see cref="TitleAdvancedSearch.IsEmpty"/>.
    /// </summary>
    Task<ListGatewayResult<FoundTitle>> SearchTitlesAsync(TitleAdvancedSearch search, ListPage page, CancellationToken cancellationToken);
}
