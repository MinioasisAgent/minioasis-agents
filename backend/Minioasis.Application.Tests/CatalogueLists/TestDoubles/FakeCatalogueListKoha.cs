using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Shared.Models;

namespace Minioasis.Application.Tests.CatalogueLists.TestDoubles;

/// <summary>
/// The gateways of the catalogue lists, answering with what the test sets and recording each call.
/// </summary>
internal sealed class FakeCatalogueListKoha :
    ISearchCatalogueListGateway,
    IFindCatalogueEntryGateway,
    IAddCatalogueEntryGateway,
    IReadCatalogueEntryGateway,
    IRenameCatalogueEntryGateway,
    IFindCatalogueEntryUseGateway,
    IDeleteCatalogueEntryGateway
{
    public ListedPage<CatalogueEntry> SearchResult { get; set; } = new(0, []);

    public IReadOnlyList<CatalogueEntry> FindResult { get; set; } = [];

    /// <summary>The number that Koha gives the added entry.</summary>
    public int AddedEntryId { get; set; } = 12;

    /// <summary>The entry that the read finds, or <see langword="null"/> when Koha has no such entry.</summary>
    public CatalogueEntryOfList? ReadResult { get; set; } = new(12, "Sunrise Press", CatalogueList.Publishers);

    /// <summary>Whether the rename finds the entry.</summary>
    public bool RenameFindsEntry { get; set; } = true;

    /// <summary>Whether a title or a copy uses the entry.</summary>
    public bool EntryUsed
    {
        get; set;
    }

    /// <summary>Whether the deletion finds the entry.</summary>
    public bool DeleteFindsEntry { get; set; } = true;

    /// <summary>Every call, by name, with the list or the number that it names.</summary>
    public List<string> Calls { get; } = [];

    public CatalogueSearch? Search
    {
        get; private set;
    }

    public ListPage? Page
    {
        get; private set;
    }

    public Task<ListedPage<CatalogueEntry>> SearchCatalogueListAsync(
        CatalogueList list,
        CatalogueSearch search,
        ListPage page,
        CancellationToken cancellationToken)
    {
        Calls.Add($"search {list}");
        Search = search;
        Page = page;
        return Task.FromResult(SearchResult);
    }

    public Task<IReadOnlyList<CatalogueEntry>> FindCatalogueEntriesAsync(
        CatalogueList list,
        string name,
        CancellationToken cancellationToken)
    {
        Calls.Add($"find {list} {name}");
        return Task.FromResult(FindResult);
    }

    public Task<int> AddCatalogueEntryAsync(
        CatalogueList list,
        string name,
        CancellationToken cancellationToken)
    {
        Calls.Add($"add {list} {name}");
        return Task.FromResult(AddedEntryId);
    }

    public Task<CatalogueEntryOfList?> ReadCatalogueEntryAsync(
        CatalogueEntryId entryId,
        CancellationToken cancellationToken)
    {
        Calls.Add($"read {entryId}");
        return Task.FromResult(ReadResult);
    }

    public Task<bool> RenameCatalogueEntryAsync(
        CatalogueEntryId entryId,
        string name,
        CancellationToken cancellationToken)
    {
        Calls.Add($"rename {entryId} {name}");
        return Task.FromResult(RenameFindsEntry);
    }

    public Task<bool> FindCatalogueEntryUseAsync(
        CatalogueList list,
        CatalogueEntryId entryId,
        CancellationToken cancellationToken)
    {
        Calls.Add($"use {list} {entryId}");
        return Task.FromResult(EntryUsed);
    }

    public Task<bool> DeleteCatalogueEntryAsync(
        CatalogueEntryId entryId,
        CancellationToken cancellationToken)
    {
        Calls.Add($"delete {entryId}");
        return Task.FromResult(DeleteFindsEntry);
    }
}
