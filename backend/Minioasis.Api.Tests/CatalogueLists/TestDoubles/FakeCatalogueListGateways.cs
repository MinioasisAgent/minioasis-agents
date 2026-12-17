using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Shared.Models;
using System.Collections.Concurrent;

namespace Minioasis.Api.Tests.CatalogueLists.TestDoubles;

/// <summary>
/// The gateways of the catalogue lists (brief 026; brief 033), answering with what the test sets and recording each call.
/// </summary>
internal sealed class FakeCatalogueListGateways :
    ISearchCatalogueListGateway,
    IFindCatalogueEntryGateway,
    IAddCatalogueEntryGateway,
    IReadCatalogueEntryGateway,
    IRenameCatalogueEntryGateway,
    IFindCatalogueEntryUseGateway,
    IDeleteCatalogueEntryGateway
{
    private readonly ConcurrentQueue<string> calls = new();

    public ListedPage<CatalogueEntry> SearchResult { get; set; } = new(0, []);

    public IReadOnlyList<CatalogueEntry> FindResult { get; set; } = [];

    public int AddedId { get; set; } = 12;

    /// <summary>The entry that the read returns; <c>null</c> is an entry that Koha does not have.</summary>
    public CatalogueEntryOfList? ReadResult { get; set; } = new(12, "Sunrise Press", CatalogueList.Publishers);

    public bool Used
    {
        get; set;
    }

    /// <summary>Every call with the list, the words, the page, the name, or the number that it was given, in order.</summary>
    public IReadOnlyList<string> Calls => [.. calls];

    public Task<ListedPage<CatalogueEntry>> SearchCatalogueListAsync(
        CatalogueList list,
        CatalogueSearch search,
        ListPage page,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"search {list} [{string.Join(", ", search.Words)}] {page.Number} {page.Size}");
        return Task.FromResult(SearchResult);
    }

    public Task<IReadOnlyList<CatalogueEntry>> FindCatalogueEntriesAsync(
        CatalogueList list,
        string name,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"find {list} {name}");
        return Task.FromResult(FindResult);
    }

    public Task<int> AddCatalogueEntryAsync(
        CatalogueList list,
        string name,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"add {list} {name}");
        return Task.FromResult(AddedId);
    }

    public Task<CatalogueEntryOfList?> ReadCatalogueEntryAsync(
        CatalogueEntryId entryId,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"read {entryId}");
        return Task.FromResult(ReadResult);
    }

    public Task<bool> RenameCatalogueEntryAsync(
        CatalogueEntryId entryId,
        string name,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"rename {entryId} {name}");
        return Task.FromResult(true);
    }

    public Task<bool> FindCatalogueEntryUseAsync(
        CatalogueList list,
        CatalogueEntryId entryId,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"use {list} {entryId}");
        return Task.FromResult(Used);
    }

    public Task<bool> DeleteCatalogueEntryAsync(
        CatalogueEntryId entryId,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"delete {entryId}");
        return Task.FromResult(true);
    }
}
