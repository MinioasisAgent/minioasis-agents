using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;

namespace Minioasis.Application.CatalogueLists.Abstractions;

/// <summary>
/// Reads one page of a catalogue list, in one read.
/// </summary>
public interface ISearchCatalogueListGateway
{
    /// <summary>
    /// Returns the entries of <paramref name="page"/> among the entries of <paramref name="list"/> whose name contains
    /// every word of <paramref name="search"/>, without regard to letter case, and the number of all of them. The
    /// library system filters and orders them by name itself, so that each page continues the previous one. A failure
    /// of Koha is thrown as <see cref="KohaFailedException"/>, and cancellation by the caller as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<ListedPage<CatalogueEntry>> SearchCatalogueListAsync(
        CatalogueList list,
        CatalogueSearch search,
        ListPage page,
        CancellationToken cancellationToken);
}
