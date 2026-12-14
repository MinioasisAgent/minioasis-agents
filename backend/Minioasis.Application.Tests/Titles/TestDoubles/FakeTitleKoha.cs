using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Results;
using Minioasis.Application.Items.Abstractions;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Items.Responses;
using Minioasis.Application.Items.Results;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Results;

namespace Minioasis.Application.Tests.Titles.TestDoubles;

/// <summary>
/// The gateways of the title capability, the item gateway that removing a copy reads, and the catalogue list gateways
/// that read entries by number and search a list (brief 032), answering with what the test sets and recording each
/// call.
/// </summary>
internal sealed class FakeTitleKoha :
    IListMaterialTypesGateway,
    IListLanguagesGateway,
    IAddTitleGateway,
    ISearchTitlesGateway,
    IGetTitleGateway,
    IAddCopyGateway,
    IUpdateTitleGateway,
    IDeleteTitleGateway,
    IUpdateCopyGateway,
    IDeleteCopyGateway,
    IGetItemGateway,
    IReadCatalogueEntriesGateway,
    ISearchCatalogueListGateway
{
    private readonly Queue<UpdateTitleOutcome> copyMaterialTypeOutcomes = new();

    public ListGatewayResult<CatalogueValue> MaterialTypes
    {
        get; set;
    } =
        ListGatewayResult<CatalogueValue>.Listed([new("BK", "Book"), new("MAG", "Magazine")]);

    public ListGatewayResult<CatalogueValue> Languages
    {
        get; set;
    } =
        ListGatewayResult<CatalogueValue>.Listed([new("chi", "Chinese"), new("eng", "English")]);

    public AddTitleGatewayResult AddTitleResult { get; set; } = AddTitleGatewayResult.Added(Title(42));

    /// <summary>The answers to the searches, in order. A search after the last one is answered with no titles.</summary>
    public Queue<ListGatewayResult<FoundTitle>> SearchResults { get; } = new();

    /// <summary>The search and the page of every search, in order.</summary>
    public List<(TitleSearch Search, ListPage Page)> Searches { get; } = [];

    /// <summary>The advanced searches of brief 025, in the order in which they were read.</summary>
    public List<(TitleAdvancedSearch Search, ListPage Page)> AdvancedSearches { get; } = [];

    public GetTitleGatewayResult GetTitleResult { get; set; } = GetTitleGatewayResult.Found(new StoredTitle(), lastModified: null, []);

    public AddCopyGatewayResult AddCopyResult { get; set; } = AddCopyGatewayResult.Added(new StoredCopy(17, "B000123", null, null, null));

    public TitleRecordGatewayResult TitleRecordResult
    {
        get; set;
    } =
        TitleRecordGatewayResult.Found(new TitleRecord(new StoredTitle { MaterialTypeId = "BK" }, "the record"));

    public UpdateTitleOutcome UpdateTitleResult { get; set; } = UpdateTitleOutcome.Updated;

    public ListGatewayResult<CopyMaterialType> CopyMaterialTypes { get; set; } = ListGatewayResult<CopyMaterialType>.Listed([]);

    public DeleteTitleOutcome DeleteTitleResult { get; set; } = DeleteTitleOutcome.Deleted;

    public UpdateCopyOutcome UpdateCopyResult { get; set; } = UpdateCopyOutcome.Updated;

    public GetItemGatewayResult GetItemResult { get; set; } = GetItemGatewayResult.Found(new GetItemResponse("17", "42", "B1", null));

    public DeleteCopyOutcome DeleteCopyResult { get; set; } = DeleteCopyOutcome.Deleted;

    public CopySourceGatewayResult CopySourceResult { get; set; } = CopySourceGatewayResult.Found(null);

    /// <summary>
    /// The entries that the library system holds, of every list: two publishers, two sources, two series, two tags,
    /// and one vendor of no list.
    /// </summary>
    public List<CatalogueEntryOfList> CatalogueEntries
    {
        get;
    } =
    [
        new(5, "Linking Publishing", CatalogueList.Publishers),
        new(6, "聯經", CatalogueList.Publishers),
        new(8, "Book Fair", CatalogueList.Sources),
        new(9, "誠品書店", CatalogueList.Sources),
        new(31, "現代詩叢", CatalogueList.Series),
        new(32, "Little Poets", CatalogueList.Series),
        new(40, "拼音", CatalogueList.Tags),
        new(41, "Poetry", CatalogueList.Tags),
        new(50, "A bookseller", null),
    ];

    /// <summary>When set, every read of a catalogue list fails with this outcome.</summary>
    public ListOutcome? CatalogueListFailure
    {
        get; set;
    }

    /// <summary>Every call, by name; a call that sets a copy's material type also names the copy and the type.</summary>
    public List<string> Calls { get; } = [];

    public TitleRecord? UpdatedRecord
    {
        get; private set;
    }

    public ItemId? RequestedCopyId
    {
        get; private set;
    }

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
        Calls.Add("listMaterialTypes");
        return Task.FromResult(MaterialTypes);
    }

    public Task<ListGatewayResult<CatalogueValue>> ListLanguagesAsync(CancellationToken cancellationToken)
    {
        Calls.Add("listLanguages");
        return Task.FromResult(Languages);
    }

    public Task<AddTitleGatewayResult> AddTitleAsync(NewTitle title, CancellationToken cancellationToken)
    {
        Calls.Add("addTitle");
        SentTitle = title;
        return Task.FromResult(AddTitleResult);
    }

    public Task<ListGatewayResult<FoundTitle>> SearchTitlesAsync(TitleSearch search, ListPage page, CancellationToken cancellationToken)
    {
        Calls.Add("searchTitles");
        Searches.Add((search, page));
        return Task.FromResult(SearchResults.TryDequeue(out var result) ? result : ListGatewayResult<FoundTitle>.Listed([]));
    }

    public Task<ListGatewayResult<FoundTitle>> SearchTitlesAsync(TitleAdvancedSearch search, ListPage page, CancellationToken cancellationToken)
    {
        Calls.Add("searchTitlesAdvanced");
        AdvancedSearches.Add((search, page));
        return Task.FromResult(SearchResults.TryDequeue(out var result) ? result : ListGatewayResult<FoundTitle>.Listed([]));
    }

    public Task<GetTitleGatewayResult> GetTitleAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        Calls.Add("getTitle");
        RequestedTitleId = titleId;
        return Task.FromResult(GetTitleResult);
    }

    public Task<AddCopyGatewayResult> AddCopyAsync(TitleId titleId, NewCopy copy, CancellationToken cancellationToken)
    {
        Calls.Add("addCopy");
        RequestedTitleId = titleId;
        SentCopy = copy;
        return Task.FromResult(AddCopyResult);
    }

    /// <summary>The outcomes of the next calls that set a copy's material type; a call after the last one succeeds.</summary>
    public FakeTitleKoha ThenSetCopyMaterialType(params UpdateTitleOutcome[] outcomes)
    {
        foreach (var outcome in outcomes)
        {
            copyMaterialTypeOutcomes.Enqueue(outcome);
        }

        return this;
    }

    public Task<TitleRecordGatewayResult> ReadTitleRecordAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        Calls.Add("readTitleRecord");
        RequestedTitleId = titleId;
        return Task.FromResult(TitleRecordResult);
    }

    public Task<UpdateTitleOutcome> UpdateTitleAsync(
        TitleId titleId,
        TitleRecord current,
        NewTitle title,
        CancellationToken cancellationToken)
    {
        Calls.Add("updateTitle");
        RequestedTitleId = titleId;
        UpdatedRecord = current;
        SentTitle = title;
        return Task.FromResult(UpdateTitleResult);
    }

    public Task<ListGatewayResult<CopyMaterialType>> ListCopyMaterialTypesAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        Calls.Add("listCopyMaterialTypes");
        return Task.FromResult(CopyMaterialTypes);
    }

    public Task<UpdateTitleOutcome> SetCopyMaterialTypeAsync(
        TitleId titleId,
        int copyId,
        string materialTypeId,
        CancellationToken cancellationToken)
    {
        Calls.Add($"setCopyMaterialType {copyId} {materialTypeId}");
        return Task.FromResult(copyMaterialTypeOutcomes.TryDequeue(out var outcome) ? outcome : UpdateTitleOutcome.Updated);
    }

    public Task<DeleteTitleOutcome> DeleteTitleAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        Calls.Add("deleteTitle");
        RequestedTitleId = titleId;
        return Task.FromResult(DeleteTitleResult);
    }

    public Task<UpdateCopyOutcome> UpdateCopyAsync(
        TitleId titleId,
        ItemId copyId,
        NewCopy copy,
        CancellationToken cancellationToken)
    {
        Calls.Add("updateCopy");
        RequestedTitleId = titleId;
        RequestedCopyId = copyId;
        SentCopy = copy;
        return Task.FromResult(UpdateCopyResult);
    }

    public Task<GetItemGatewayResult> GetItemAsync(ItemId itemId, CancellationToken cancellationToken)
    {
        Calls.Add("getItem");
        RequestedCopyId = itemId;
        return Task.FromResult(GetItemResult);
    }

    public Task<CopySourceGatewayResult> ReadCopySourceAsync(TitleId titleId, ItemId copyId, CancellationToken cancellationToken)
    {
        Calls.Add("readCopySource");
        RequestedTitleId = titleId;
        RequestedCopyId = copyId;
        return Task.FromResult(CopySourceResult);
    }

    /// <summary>
    /// Records <c>readEntries {numbers}</c>, with the numbers joined by commas in the order given, and returns the
    /// entries with those numbers.
    /// </summary>
    public Task<ListGatewayResult<CatalogueEntryOfList>> ReadCatalogueEntriesAsync(
        IReadOnlyCollection<CatalogueEntryId> entryIds,
        CancellationToken cancellationToken)
    {
        Calls.Add($"readEntries {string.Join(',', entryIds.Select(entryId => entryId.Value))}");
        if (CatalogueListFailure is { } failure)
        {
            return Task.FromResult(ListGatewayResult<CatalogueEntryOfList>.Failed(failure));
        }

        return Task.FromResult(ListGatewayResult<CatalogueEntryOfList>.Listed(
            [.. CatalogueEntries.Where(entry => entryIds.Any(entryId => entryId.Value == entry.Id))]));
    }

    /// <summary>
    /// Records <c>searchList {list} {words}</c> and returns the entries of the list whose name contains every word,
    /// without regard to letter case, in name order, as Koha does.
    /// </summary>
    public Task<SearchCatalogueListGatewayResult> SearchCatalogueListAsync(
        CatalogueList list,
        CatalogueSearch search,
        ListPage page,
        CancellationToken cancellationToken)
    {
        Calls.Add($"searchList {list} {string.Join(' ', search.Words)} {page.Number}/{page.Size}");
        if (CatalogueListFailure is { } failure)
        {
            return Task.FromResult(SearchCatalogueListGatewayResult.Failed(failure));
        }

        List<CatalogueEntry> found =
        [
            .. CatalogueEntries
                .Where(entry => entry.List == list
                    && search.Words.All(word => entry.Name.Contains(word, StringComparison.OrdinalIgnoreCase)))
                .OrderBy(entry => entry.Name, StringComparer.Ordinal)
                .Select(entry => new CatalogueEntry(entry.Id, entry.Name)),
        ];
        return Task.FromResult(SearchCatalogueListGatewayResult.Listed(found.Count, found));
    }

    public Task<DeleteCopyOutcome> DeleteCopyAsync(ItemId copyId, CancellationToken cancellationToken)
    {
        Calls.Add("deleteCopy");
        RequestedCopyId = copyId;
        return Task.FromResult(DeleteCopyResult);
    }
}
