using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Outcomes;
using Minioasis.Application.CatalogueLists.Results;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;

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
    public SearchCatalogueListGatewayResult SearchResult
    {
        get; set;
    } = SearchCatalogueListGatewayResult.Listed(0, []);

    public ListGatewayResult<CatalogueEntry> FindResult { get; set; } = ListGatewayResult<CatalogueEntry>.Listed([]);

    public AddCatalogueEntryGatewayResult AddResult { get; set; } = AddCatalogueEntryGatewayResult.Added(12);

    public ReadCatalogueEntryGatewayResult ReadResult
    {
        get; set;
    } = ReadCatalogueEntryGatewayResult.Found(CatalogueList.Publishers, "Sunrise Press");

    public RenameCatalogueEntryOutcome RenameResult { get; set; } = RenameCatalogueEntryOutcome.Renamed;

    public CatalogueEntryUseOutcome UseResult { get; set; } = CatalogueEntryUseOutcome.Unused;

    public DeleteCatalogueEntryOutcome DeleteResult { get; set; } = DeleteCatalogueEntryOutcome.Deleted;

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

    public Task<SearchCatalogueListGatewayResult> SearchCatalogueListAsync(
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

    public Task<ListGatewayResult<CatalogueEntry>> FindCatalogueEntriesAsync(
        CatalogueList list,
        string name,
        CancellationToken cancellationToken)
    {
        Calls.Add($"find {list} {name}");
        return Task.FromResult(FindResult);
    }

    public Task<AddCatalogueEntryGatewayResult> AddCatalogueEntryAsync(
        CatalogueList list,
        string name,
        CancellationToken cancellationToken)
    {
        Calls.Add($"add {list} {name}");
        return Task.FromResult(AddResult);
    }

    public Task<ReadCatalogueEntryGatewayResult> ReadCatalogueEntryAsync(
        CatalogueEntryId entryId,
        CancellationToken cancellationToken)
    {
        Calls.Add($"read {entryId}");
        return Task.FromResult(ReadResult);
    }

    public Task<RenameCatalogueEntryOutcome> RenameCatalogueEntryAsync(
        CatalogueEntryId entryId,
        string name,
        CancellationToken cancellationToken)
    {
        Calls.Add($"rename {entryId} {name}");
        return Task.FromResult(RenameResult);
    }

    public Task<CatalogueEntryUseOutcome> FindCatalogueEntryUseAsync(
        CatalogueList list,
        CatalogueEntryId entryId,
        CancellationToken cancellationToken)
    {
        Calls.Add($"use {list} {entryId}");
        return Task.FromResult(UseResult);
    }

    public Task<DeleteCatalogueEntryOutcome> DeleteCatalogueEntryAsync(
        CatalogueEntryId entryId,
        CancellationToken cancellationToken)
    {
        Calls.Add($"delete {entryId}");
        return Task.FromResult(DeleteResult);
    }
}
