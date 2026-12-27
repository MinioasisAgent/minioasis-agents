using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Titles.Abstractions;

/// <summary>
/// Asks the library system whether a title exists at a position of a title search, so that the titles can be counted
/// (brief 010, part 3, rule 6).
/// </summary>
public interface ICountTitlesGateway
{
    /// <summary>
    /// Returns whether at least <paramref name="position"/> titles match every word of <paramref name="search"/>, or
    /// exist at all when the search has no words, as <see cref="ISearchTitlesGateway"/> finds them. The position is at
    /// least 1. A failure of Koha is thrown as <see cref="KohaFailedException"/>, and cancellation by the caller as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<bool> HasTitleAtAsync(TitleSearch search, int position, CancellationToken cancellationToken);

    /// <summary>
    /// Returns whether at least <paramref name="position"/> titles meet every filled field of
    /// <paramref name="search"/>, as <see cref="ISearchTitlesGateway"/> finds them. The search is not
    /// <see cref="TitleAdvancedSearch.IsEmpty"/>, and its list fields already hold their entries.
    /// </summary>
    Task<bool> HasTitleAtAsync(TitleAdvancedSearch search, int position, CancellationToken cancellationToken);
}
