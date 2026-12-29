using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Results;
using System.Collections.Concurrent;

namespace Minioasis.Api.Tests.Titles.TestDoubles;

/// <summary>
/// The six gateways of the title capability that briefs 010 and 013 read or write, and the catalogue list gateways that
/// read entries by number and search a list (brief 032), and the read of every current reservation (brief 010, rule 7),
/// answering with what the test sets and recording each call.
/// </summary>
internal sealed class FakeTitleGateways :
    IListMaterialTypesGateway,
    IAddTitleGateway,
    ISearchTitlesGateway,
    ICountTitlesGateway,
    IGetTitleGateway,
    IAddCopyGateway,
    IReadCatalogueEntriesGateway,
    ISearchCatalogueListGateway,
    IListReservationsToFetchGateway
{
    private readonly ConcurrentQueue<string> calls = new();

    public IReadOnlyList<CatalogueValue> MaterialTypes
    {
        get; set;
    } = [new("MAG", "Magazine"), new("BK", "Book")];

    public TitleId AddedTitleId { get; set; } = Title(42);

    /// <summary>The answers to the searches, in order. A search after the last one is answered with no titles.</summary>
    public ConcurrentQueue<IReadOnlyList<FoundTitle>> SearchResults { get; } = new();

    /// <summary>The search and the page of every search, in order.</summary>
    public ConcurrentQueue<(TitleSearch Search, ListPage Page)> Searches { get; } = new();

    /// <summary>The advanced searches of brief 025.</summary>
    public ConcurrentQueue<(TitleAdvancedSearch Search, ListPage Page)> AdvancedSearches { get; } = new();

    /// <summary>Every current reservation, of every title.</summary>
    public IReadOnlyList<ReservationWithPatron> Reservations { get; set; } = [];

    /// <summary>The failure that the read of the reservations throws, or <c>null</c>.</summary>
    public Exception? ReservationsFailure
    {
        get; set;
    }

    /// <summary>The title that the read returns; <c>null</c> is a title that Koha does not have.</summary>
    public TitleWithCopies? StoredTitle { get; set; } = new(new StoredTitle(), LastModified: null, []);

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

    /// <summary>The number of titles that match any search that the count asks about (brief 010, rule 6).</summary>
    public int TitleCount
    {
        get; set;
    }

    /// <summary>The failure that every read of the count throws, or <c>null</c>.</summary>
    public Exception? CountFailure
    {
        get; set;
    }

    /// <summary>The text search of every read of the count.</summary>
    public ConcurrentQueue<TitleSearch> CountSearches { get; } = new();

    /// <summary>The advanced search of every read of the count.</summary>
    public ConcurrentQueue<TitleAdvancedSearch> CountAdvancedSearches { get; } = new();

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

    public Task<IReadOnlyList<CatalogueValue>> ListMaterialTypesAsync(CancellationToken cancellationToken)
    {
        calls.Enqueue("listMaterialTypes");
        return Task.FromResult(MaterialTypes);
    }

    public Task<TitleId> AddTitleAsync(NewTitle title, CancellationToken cancellationToken)
    {
        calls.Enqueue("addTitle");
        SentTitle = title;
        return Task.FromResult(AddedTitleId);
    }

    public Task<IReadOnlyList<FoundTitle>> SearchTitlesAsync(TitleSearch search, ListPage page, CancellationToken cancellationToken)
    {
        calls.Enqueue("searchTitles");
        Searches.Enqueue((search, page));
        return Task.FromResult(SearchResults.TryDequeue(out var result) ? result : []);
    }

    public Task<IReadOnlyList<FoundTitle>> SearchTitlesAsync(TitleAdvancedSearch search, ListPage page, CancellationToken cancellationToken)
    {
        calls.Enqueue("searchTitlesAdvanced");
        AdvancedSearches.Enqueue((search, page));
        return Task.FromResult(SearchResults.TryDequeue(out var result) ? result : []);
    }

    public Task<IReadOnlyList<ReservationWithPatron>> ListReservationsAsync(CancellationToken cancellationToken)
    {
        calls.Enqueue("listReservations");
        return ReservationsFailure is { } failure
            ? Task.FromException<IReadOnlyList<ReservationWithPatron>>(failure)
            : Task.FromResult(Reservations);
    }

    public Task<bool> HasTitleAtAsync(TitleSearch search, int position, CancellationToken cancellationToken)
    {
        CountSearches.Enqueue(search);
        return HasTitleAt(position);
    }

    public Task<bool> HasTitleAtAsync(TitleAdvancedSearch search, int position, CancellationToken cancellationToken)
    {
        CountAdvancedSearches.Enqueue(search);
        return HasTitleAt(position);
    }

    public Task<TitleWithCopies?> GetTitleAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        calls.Enqueue("getTitle");
        RequestedTitleId = titleId;
        return Task.FromResult(StoredTitle);
    }

    public Task<AddCopyGatewayResult> AddCopyAsync(TitleId titleId, NewCopy copy, CancellationToken cancellationToken)
    {
        calls.Enqueue("addCopy");
        RequestedTitleId = titleId;
        SentCopy = copy;
        return Task.FromResult(AddCopyResult);
    }

    public Task<IReadOnlyList<CatalogueEntryOfList>> ReadCatalogueEntriesAsync(
        IReadOnlyCollection<CatalogueEntryId> entryIds,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"readEntries {string.Join(',', entryIds.Select(entryId => entryId.Value))}");
        return Task.FromResult<IReadOnlyList<CatalogueEntryOfList>>(
            [.. CatalogueEntries.Where(entry => entryIds.Any(entryId => entryId.Value == entry.Id))]);
    }

    public Task<ListedPage<CatalogueEntry>> SearchCatalogueListAsync(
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
        return Task.FromResult(new ListedPage<CatalogueEntry>(found.Count, found));
    }

    private Task<bool> HasTitleAt(int position)
    {
        calls.Enqueue("countTitles");
        return CountFailure is { } failure ? Task.FromException<bool>(failure) : Task.FromResult(position <= TitleCount);
    }
}
