using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Items.Abstractions;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Items.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Results;

namespace Minioasis.Application.Tests.Titles.TestDoubles;

/// <summary>
/// The gateways of the title capability, the item gateway that removing a copy reads, and the catalogue list gateways
/// that read entries by number and search a list (brief 032), and the read of the copies that reservations name (brief
/// 010, rule 7), answering with what the test sets and recording each call.
/// </summary>
internal sealed class FakeTitleKoha :
    IListMaterialTypesGateway,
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
    ISearchCatalogueListGateway,
    IListReservedCopiesGateway
{
    public IReadOnlyList<CatalogueValue> MaterialTypes { get; set; } = [new("BK", "Book"), new("MAG", "Magazine")];

    public TitleId AddedTitleId { get; set; } = Title(42);

    /// <summary>
    /// The answers to the searches, in order. A search after the last one is answered with no titles, or with the failure
    /// that <see cref="Failures"/> gives.
    /// </summary>
    public Queue<IReadOnlyList<FoundTitle>> SearchResults { get; } = new();

    /// <summary>The search and the page of every search, in order.</summary>
    public List<(TitleSearch Search, ListPage Page)> Searches { get; } = [];

    /// <summary>The advanced searches of brief 025, in the order in which they were read.</summary>
    public List<(TitleAdvancedSearch Search, ListPage Page)> AdvancedSearches { get; } = [];

    /// <summary>The item numbers of the copies that current reservations name.</summary>
    public IReadOnlySet<int> ReservedCopies { get; set; } = new HashSet<int>();

    /// <summary>When set, a text search is recorded, then waits for this task before it answers or fails.</summary>
    public Func<CancellationToken, Task>? BeforeSearchAnswer
    {
        get; set;
    }

    /// <summary>When set, the read of the reserved copies is recorded, then waits for this task before it answers or fails.</summary>
    public Func<CancellationToken, Task>? BeforeReservedCopiesAnswer
    {
        get; set;
    }

    /// <summary>The title that the read finds, or <see langword="null"/> when Koha has no such title.</summary>
    public TitleWithCopies? GetTitleResult { get; set; } = new(new StoredTitle(), null, []);

    public AddCopyGatewayResult AddCopyResult { get; set; } = AddCopyGatewayResult.Added(new StoredCopy(17, "B000123", null, null, null));

    /// <summary>The record that the read finds, or <see langword="null"/> when Koha has no such title.</summary>
    public TitleRecord? TitleRecordResult { get; set; } = new(new StoredTitle { MaterialTypeId = "BK" }, "the record");

    public IReadOnlyList<CopyMaterialType> CopyMaterialTypes { get; set; } = [];

    public DeleteTitleOutcome DeleteTitleResult { get; set; } = DeleteTitleOutcome.Deleted;

    public UpdateCopyOutcome UpdateCopyResult { get; set; } = UpdateCopyOutcome.Updated;

    public GetItemResponse? GetItemResult { get; set; } = new("17", "42", "B1", null);

    public DeleteCopyOutcome DeleteCopyResult { get; set; } = DeleteCopyOutcome.Deleted;

    /// <summary>The source that the copy holds, or <see langword="null"/> when the title has no such copy.</summary>
    public CopySource? CopySourceResult { get; set; } = new(null);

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

    /// <summary>When set, every read of a catalogue list throws this failure.</summary>
    public KohaFailedException? CatalogueListFailure
    {
        get; set;
    }

    /// <summary>Every call, by name; a call that sets a copy's material type also names the copy and the type.</summary>
    public List<string> Calls { get; } = [];

    /// <summary>
    /// The writes of a title or of a copy's material type, the text searches, and the read of the reserved copies, by
    /// their names in <see cref="Calls"/>, that throw the failure given.
    /// </summary>
    public Dictionary<string, KohaFailedException> Failures { get; } = [];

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

    public Task<IReadOnlyList<CatalogueValue>> ListMaterialTypesAsync(CancellationToken cancellationToken)
    {
        Calls.Add("listMaterialTypes");
        return Task.FromResult(MaterialTypes);
    }

    public Task<TitleId> AddTitleAsync(NewTitle title, CancellationToken cancellationToken)
    {
        Calls.Add("addTitle");
        SentTitle = title;
        return Task.FromResult(AddedTitleId);
    }

    public async Task<IReadOnlyList<FoundTitle>> SearchTitlesAsync(TitleSearch search, ListPage page, CancellationToken cancellationToken)
    {
        Calls.Add("searchTitles");
        Searches.Add((search, page));
        await (BeforeSearchAnswer?.Invoke(cancellationToken) ?? Task.CompletedTask);
        if (SearchResults.TryDequeue(out var result))
        {
            return result;
        }

        await Answer("searchTitles");
        return [];
    }

    public Task<IReadOnlyList<FoundTitle>> SearchTitlesAsync(TitleAdvancedSearch search, ListPage page, CancellationToken cancellationToken)
    {
        Calls.Add("searchTitlesAdvanced");
        AdvancedSearches.Add((search, page));
        return Task.FromResult(SearchResults.TryDequeue(out var result) ? result : []);
    }

    public async Task<IReadOnlySet<int>> ListReservedCopiesAsync(CancellationToken cancellationToken)
    {
        Calls.Add("listReservedCopies");
        await (BeforeReservedCopiesAnswer?.Invoke(cancellationToken) ?? Task.CompletedTask);
        await Answer("listReservedCopies");
        return ReservedCopies;
    }

    public Task<TitleWithCopies?> GetTitleAsync(TitleId titleId, CancellationToken cancellationToken)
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

    public Task<TitleRecord?> ReadTitleRecordAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        Calls.Add("readTitleRecord");
        RequestedTitleId = titleId;
        return Task.FromResult(TitleRecordResult);
    }

    public Task UpdateTitleAsync(
        TitleId titleId,
        TitleRecord current,
        NewTitle title,
        CancellationToken cancellationToken)
    {
        Calls.Add("updateTitle");
        RequestedTitleId = titleId;
        UpdatedRecord = current;
        SentTitle = title;
        return Answer("updateTitle");
    }

    public Task<IReadOnlyList<CopyMaterialType>> ListCopyMaterialTypesAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        Calls.Add("listCopyMaterialTypes");
        return Task.FromResult(CopyMaterialTypes);
    }

    public Task SetCopyMaterialTypeAsync(
        TitleId titleId,
        int copyId,
        string materialTypeId,
        CancellationToken cancellationToken)
    {
        Calls.Add($"setCopyMaterialType {copyId} {materialTypeId}");
        return Answer($"setCopyMaterialType {copyId} {materialTypeId}");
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

    public Task<GetItemResponse?> GetItemAsync(ItemId itemId, CancellationToken cancellationToken)
    {
        Calls.Add("getItem");
        RequestedCopyId = itemId;
        return Task.FromResult(GetItemResult);
    }

    public Task<CopySource?> ReadCopySourceAsync(TitleId titleId, ItemId copyId, CancellationToken cancellationToken)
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
    public Task<IReadOnlyList<CatalogueEntryOfList>> ReadCatalogueEntriesAsync(
        IReadOnlyCollection<CatalogueEntryId> entryIds,
        CancellationToken cancellationToken)
    {
        Calls.Add($"readEntries {string.Join(',', entryIds.Select(entryId => entryId.Value))}");
        if (CatalogueListFailure is { } failure)
        {
            throw failure;
        }

        return Task.FromResult<IReadOnlyList<CatalogueEntryOfList>>(
            [.. CatalogueEntries.Where(entry => entryIds.Any(entryId => entryId.Value == entry.Id))]);
    }

    /// <summary>
    /// Records <c>searchList {list} {words}</c> and returns the entries of the list whose name contains every word,
    /// without regard to letter case, in name order, as Koha does.
    /// </summary>
    public Task<ListedPage<CatalogueEntry>> SearchCatalogueListAsync(
        CatalogueList list,
        CatalogueSearch search,
        ListPage page,
        CancellationToken cancellationToken)
    {
        Calls.Add($"searchList {list} {string.Join(' ', search.Words)} {page.Number}/{page.Size}");
        if (CatalogueListFailure is { } failure)
        {
            throw failure;
        }

        List<CatalogueEntry> found =
        [
            .. CatalogueEntries
                .Where(entry => entry.List == list
                    && search.Words.All(word => entry.Name.Contains(word, StringComparison.OrdinalIgnoreCase)))
                .OrderBy(entry => entry.Name, StringComparer.Ordinal)
                .Select(entry => new CatalogueEntry(entry.Id, entry.Name)),
        ];
        return Task.FromResult(new ListedPage<CatalogueEntry>(found.Count, found));
    }

    public Task<DeleteCopyOutcome> DeleteCopyAsync(ItemId copyId, CancellationToken cancellationToken)
    {
        Calls.Add("deleteCopy");
        RequestedCopyId = copyId;
        return Task.FromResult(DeleteCopyResult);
    }

    private Task Answer(string call) =>
        Failures.TryGetValue(call, out var failure) ? Task.FromException(failure) : Task.CompletedTask;
}
