using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Outcomes;
using Minioasis.Application.CatalogueLists.Results;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;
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

    /// <summary>Every call with the list, the words, the page, the name, or the number that it was given, in order.</summary>
    public IReadOnlyList<string> Calls => [.. calls];

    public Task<SearchCatalogueListGatewayResult> SearchCatalogueListAsync(
        CatalogueList list,
        CatalogueSearch search,
        ListPage page,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"search {list} [{string.Join(", ", search.Words)}] {page.Number} {page.Size}");
        return Task.FromResult(SearchResult);
    }

    public Task<ListGatewayResult<CatalogueEntry>> FindCatalogueEntriesAsync(
        CatalogueList list,
        string name,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"find {list} {name}");
        return Task.FromResult(FindResult);
    }

    public Task<AddCatalogueEntryGatewayResult> AddCatalogueEntryAsync(
        CatalogueList list,
        string name,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"add {list} {name}");
        return Task.FromResult(AddResult);
    }

    public Task<ReadCatalogueEntryGatewayResult> ReadCatalogueEntryAsync(
        CatalogueEntryId entryId,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"read {entryId}");
        return Task.FromResult(ReadResult);
    }

    public Task<RenameCatalogueEntryOutcome> RenameCatalogueEntryAsync(
        CatalogueEntryId entryId,
        string name,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"rename {entryId} {name}");
        return Task.FromResult(RenameResult);
    }

    public Task<CatalogueEntryUseOutcome> FindCatalogueEntryUseAsync(
        CatalogueList list,
        CatalogueEntryId entryId,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"use {list} {entryId}");
        return Task.FromResult(UseResult);
    }

    public Task<DeleteCatalogueEntryOutcome> DeleteCatalogueEntryAsync(
        CatalogueEntryId entryId,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"delete {entryId}");
        return Task.FromResult(DeleteResult);
    }
}
