using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Results;
using System.Collections.Concurrent;

namespace Minioasis.Api.Tests.Titles.TestDoubles;

/// <summary>
/// The six gateways of the title capability that briefs 010 and 013 read or write, and the catalogue list gateway that
/// checks a publisher or a source (brief 026), answering with what the test sets and recording each call.
/// </summary>
internal sealed class FakeTitleGateways :
    IListMaterialTypesGateway,
    IListLanguagesGateway,
    IAddTitleGateway,
    ISearchTitlesGateway,
    IGetTitleGateway,
    IAddCopyGateway,
    IFindCatalogueEntryGateway
{
    private readonly ConcurrentQueue<string> calls = new();

    public ListGatewayResult<CatalogueValue> MaterialTypes
    {
        get; set;
    } =
        ListGatewayResult<CatalogueValue>.Listed([new("MAG", "Magazine"), new("BK", "Book")]);

    public ListGatewayResult<CatalogueValue> Languages
    {
        get; set;
    } =
        ListGatewayResult<CatalogueValue>.Listed([new("eng", "English"), new("chi", "Chinese")]);

    public AddTitleGatewayResult AddTitleResult { get; set; } = AddTitleGatewayResult.Added(Title(42));

    /// <summary>The answers to the searches, in order. A search after the last one is answered with no titles.</summary>
    public ConcurrentQueue<ListGatewayResult<FoundTitle>> SearchResults { get; } = new();

    /// <summary>The search and the page of every search, in order.</summary>
    public ConcurrentQueue<(TitleSearch Search, ListPage Page)> Searches { get; } = new();

    /// <summary>The advanced searches of brief 025.</summary>
    public ConcurrentQueue<(TitleAdvancedSearch Search, ListPage Page)> AdvancedSearches { get; } = new();

    public GetTitleGatewayResult GetTitleResult { get; set; } = GetTitleGatewayResult.Found(new StoredTitle(), lastModified: null, []);

    public AddCopyGatewayResult AddCopyResult { get; set; } = AddCopyGatewayResult.Added(new StoredCopy(17, "B000123", null, null, null));

    /// <summary>The entries of the publisher list and the source list; a read for a name returns those whose name it is.</summary>
    public List<(CatalogueList List, CatalogueEntry Entry)> CatalogueEntries
    {
        get;
    } =
    [
        (CatalogueList.Publishers, new CatalogueEntry(5, "聯經")),
        (CatalogueList.Sources, new CatalogueEntry(8, "Book Fair")),
    ];

    /// <summary>Every call, in order; empty when Koha was not called.</summary>
    public IReadOnlyList<string> Calls => [.. calls];

    public NewTitle? SentTitle
    {
        get; private set;
    }

    public TitleId? RequestedTitleId
    {
        get; private set;
    }

    public NewCopy? SentCopy
    {
        get; private set;
    }

    public static TitleId Title(int id) =>
        TitleId.TryCreate(id, out var titleId) ? titleId : throw new ArgumentOutOfRangeException(nameof(id));

    public Task<ListGatewayResult<CatalogueValue>> ListMaterialTypesAsync(CancellationToken cancellationToken)
    {
        calls.Enqueue("listMaterialTypes");
        return Task.FromResult(MaterialTypes);
    }

    public Task<ListGatewayResult<CatalogueValue>> ListLanguagesAsync(CancellationToken cancellationToken)
    {
        calls.Enqueue("listLanguages");
        return Task.FromResult(Languages);
    }

    public Task<AddTitleGatewayResult> AddTitleAsync(NewTitle title, CancellationToken cancellationToken)
    {
        calls.Enqueue("addTitle");
        SentTitle = title;
        return Task.FromResult(AddTitleResult);
    }

    public Task<ListGatewayResult<FoundTitle>> SearchTitlesAsync(TitleSearch search, ListPage page, CancellationToken cancellationToken)
    {
        calls.Enqueue("searchTitles");
        Searches.Enqueue((search, page));
        return Task.FromResult(SearchResults.TryDequeue(out var result) ? result : ListGatewayResult<FoundTitle>.Listed([]));
    }

    public Task<ListGatewayResult<FoundTitle>> SearchTitlesAsync(TitleAdvancedSearch search, ListPage page, CancellationToken cancellationToken)
    {
        calls.Enqueue("searchTitlesAdvanced");
        AdvancedSearches.Enqueue((search, page));
        return Task.FromResult(SearchResults.TryDequeue(out var result) ? result : ListGatewayResult<FoundTitle>.Listed([]));
    }

    public Task<GetTitleGatewayResult> GetTitleAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        calls.Enqueue("getTitle");
        RequestedTitleId = titleId;
        return Task.FromResult(GetTitleResult);
    }

    public Task<AddCopyGatewayResult> AddCopyAsync(TitleId titleId, NewCopy copy, CancellationToken cancellationToken)
    {
        calls.Enqueue("addCopy");
        RequestedTitleId = titleId;
        SentCopy = copy;
        return Task.FromResult(AddCopyResult);
    }

    public Task<ListGatewayResult<CatalogueEntry>> FindCatalogueEntriesAsync(
        CatalogueList list,
        string name,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"find {list} {name}");
        return Task.FromResult(ListGatewayResult<CatalogueEntry>.Listed(
        [
            .. CatalogueEntries
                .Where(held => held.List == list && string.Equals(held.Entry.Name, name, StringComparison.OrdinalIgnoreCase))
                .Select(held => held.Entry),
        ]));
    }
}
