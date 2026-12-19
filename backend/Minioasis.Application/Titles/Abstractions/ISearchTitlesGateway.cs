using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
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
    /// number first, so that each page continues the previous one. Each title comes with all of its copies, also when a
    /// word matched only a copy's barcode (brief 041, rule 2). A failure of Koha is thrown as
    /// <see cref="KohaFailedException"/>, and cancellation by the caller as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<IReadOnlyList<FoundTitle>> SearchTitlesAsync(TitleSearch search, ListPage page, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the titles of <paramref name="page"/> among those that meet every filled field of
    /// <paramref name="search"/> (brief 025, part 3, rules 1, 2, and 6), in the same order as the other overload. Each
    /// title comes with all of its copies, also when a copy field is filled (rule 5). The search is not
    /// <see cref="TitleAdvancedSearch.IsEmpty"/>.
    /// </summary>
    Task<IReadOnlyList<FoundTitle>> SearchTitlesAsync(TitleAdvancedSearch search, ListPage page, CancellationToken cancellationToken);
}
