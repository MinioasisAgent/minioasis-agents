using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Results;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Results;
using System.Collections.Concurrent;

namespace Minioasis.Api.Tests.Titles.TestDoubles;

/// <summary>
/// The six gateways of the title capability that briefs 010 and 013 read or write, and the catalogue list gateways that
/// read entries by number and search a list (brief 032), answering with what the test sets and recording each call.
/// </summary>
internal sealed class FakeTitleGateways :
    IListMaterialTypesGateway,
    IListLanguagesGateway,
    IAddTitleGateway,
    ISearchTitlesGateway,
    IGetTitleGateway,
    IAddCopyGateway,
    IReadCatalogueEntriesGateway,
    ISearchCatalogueListGateway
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

    /// <summary>The entries of the lists, which a read by number and a search of a list return.</summary>
    public List<CatalogueEntryOfList> CatalogueEntries
    {
        get;
    } =
    [
        new(5, "聯經", CatalogueList.Publishers),
        new(8, "Book Fair", CatalogueList.Sources),
        new(31, "現代詩叢", CatalogueList.Series),
        new(40, "拼音", CatalogueList.Tags),
        new(41, "Poetry", CatalogueList.Tags),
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

    public Task<ListGatewayResult<CatalogueEntryOfList>> ReadCatalogueEntriesAsync(
        IReadOnlyCollection<CatalogueEntryId> entryIds,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"readEntries {string.Join(',', entryIds.Select(entryId => entryId.Value))}");
        return Task.FromResult(ListGatewayResult<CatalogueEntryOfList>.Listed(
            [.. CatalogueEntries.Where(entry => entryIds.Any(entryId => entryId.Value == entry.Id))]));
    }

    public Task<SearchCatalogueListGatewayResult> SearchCatalogueListAsync(
        CatalogueList list,
        CatalogueSearch search,
        ListPage page,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"searchList {list} {string.Join(' ', search.Words)}");
        List<CatalogueEntry> found =
        [
            .. CatalogueEntries
                .Where(entry => entry.List == list
                    && search.Words.All(word => entry.Name.Contains(word, StringComparison.OrdinalIgnoreCase)))
                .Select(entry => new CatalogueEntry(entry.Id, entry.Name)),
        ];
        return Task.FromResult(SearchCatalogueListGatewayResult.Listed(found.Count, found));
    }
}
