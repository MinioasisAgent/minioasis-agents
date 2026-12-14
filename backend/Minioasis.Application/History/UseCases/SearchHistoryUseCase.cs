using Minioasis.Application.History.Abstractions;
using Minioasis.Application.History.Errors;
using Minioasis.Application.History.Models;
using Minioasis.Application.History.Requests;
using Minioasis.Application.History.Responses;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using System.Globalization;

namespace Minioasis.Application.History.UseCases;

/// <summary>
/// Lists one page of the history in the chosen order (<c>searchHistory</c>, brief 034, part 3, and brief 035, part 3).
/// The page of the log is read
/// first; then, for that page's events only, the copies, the titles, and the patrons that they name, with one read
/// each. When a read fails, nothing is returned in part.
/// </summary>
public sealed class SearchHistoryUseCase(IHistoryGateway gateway, LibraryCalendar calendar) : IUseCase<SearchHistoryRequest, HistoryPageResponse>
{
    /// <summary>The most values that <c>events</c> may hold (brief 035, part 3).</summary>
    private const int MaximumEvents = 8;

    /// <summary>The values of <c>events</c> in the contract, and the events that each chooses (brief 034, step 4).</summary>
    private static readonly Dictionary<string, HistoryEventFilter> Filters = new(StringComparer.Ordinal)
    {
        ["checkedOut"] = HistoryEventFilter.CheckedOut,
        ["returned"] = HistoryEventFilter.Returned,
        ["renewed"] = HistoryEventFilter.Renewed,
        ["titleAdded"] = HistoryEventFilter.TitleAdded,
        ["copyAdded"] = HistoryEventFilter.CopyAdded,
        ["lostOrFound"] = HistoryEventFilter.LostOrFound,
        ["copyRemoved"] = HistoryEventFilter.CopyRemoved,
        ["titleRemoved"] = HistoryEventFilter.TitleRemoved,
    };

    /// <summary>The values of <c>order</c> in the contract (brief 035, part 3).</summary>
    private static readonly Dictionary<string, HistoryOrder> Orders = new(StringComparer.Ordinal)
    {
        ["newestFirst"] = HistoryOrder.NewestFirst,
        ["oldestFirst"] = HistoryOrder.OldestFirst,
    };

    public async Task<ApplicationResult<HistoryPageResponse>> ExecuteAsync(
        SearchHistoryRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.IsMalformed
            || !TryReadEvents(request.Events, out var events)
            || !Orders.TryGetValue(request.Order, out var order)
            || !TryReadDate(request.From, out var from)
            || !TryReadDate(request.To, out var to))
        {
            return Failure(HistoryErrorDefinitions.InvalidRequest);
        }

        if (!ListPage.TryCreate(request.Page, request.PageSize, out var page))
        {
            return Failure(HistoryErrorDefinitions.InvalidPage);
        }

        if (from > to)
        {
            return Failure(HistoryErrorDefinitions.InvalidDateRange);
        }

        var log = await gateway.ReadLogAsync(new HistoryQuery(events, order, Since(from), Before(to)), page, cancellationToken);
        if (!log.IsListed)
        {
            return Failure(ListRules.ErrorOf(log.Outcome));
        }

        var entries = log.Events;
        var copies = await ReadAsync(
            entries.Where(entry => entry.Kind != HistoryEventKind.CopyRemoved).Select(entry => entry.CopyNumber),
            gateway.ReadCopiesAsync,
            copy => copy.Number,
            cancellationToken);
        if (copies.Error is not null)
        {
            return Failure(copies.Error);
        }

        var titles = await ReadAsync(
            entries.Select(entry => TitleNumberOf(entry, copies.Found)),
            gateway.ReadTitlesAsync,
            title => title.Number,
            cancellationToken);
        if (titles.Error is not null)
        {
            return Failure(titles.Error);
        }

        var patrons = await ReadAsync(
            entries.Select(entry => entry.PatronNumber),
            gateway.ReadPatronsAsync,
            patron => patron.Number,
            cancellationToken);
        if (patrons.Error is not null)
        {
            return Failure(patrons.Error);
        }

        return ApplicationResult<HistoryPageResponse>.Success(new HistoryPageResponse(
            log.Total,
            [.. entries.Select(entry => ToResponse(entry, copies.Found, titles.Found, patrons.Found))]));
    }

    /// <summary>
    /// Whether <paramref name="texts"/> holds at most <see cref="MaximumEvents"/> values, each one of the contract's
    /// values of <c>events</c>. The chosen events are each taken once (rule 1), in the order of
    /// <see cref="HistoryEventFilter"/>; none chooses every event.
    /// </summary>
    private static bool TryReadEvents(IReadOnlyList<string> texts, out IReadOnlyList<HistoryEventFilter> events)
    {
        events = [];
        if (texts.Count > MaximumEvents)
        {
            return false;
        }

        var chosen = new List<HistoryEventFilter>();

        foreach (var text in texts)
        {
            if (!Filters.TryGetValue(text, out var filter))
            {
                return false;
            }

            chosen.Add(filter);
        }

        events = [.. chosen.Distinct().Order()];
        return true;
    }

    /// <summary>
    /// Whether <paramref name="text"/> is <c>null</c>, which is no date, or a date <c>YYYY-MM-DD</c>.
    /// </summary>
    private static bool TryReadDate(string? text, out DateOnly? date)
    {
        date = null;
        if (text is null)
        {
            return true;
        }

        if (!DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value))
        {
            return false;
        }

        date = value;
        return true;
    }

    /// <summary>
    /// The start of <paramref name="from"/> in the library's time zone (rule 2). The first day that a date can name
    /// sets no first moment, because no event lies before it and its start may not be a moment that can be written.
    /// </summary>
    private DateTimeOffset? Since(DateOnly? from) =>
        from is { } day && day > DateOnly.MinValue ? calendar.StartOf(day) : null;

    /// <summary>
    /// The end of <paramref name="to"/> in the library's time zone, which is the start of the next day (rule 2). The last
    /// day that a date can name sets no end.
    /// </summary>
    private DateTimeOffset? Before(DateOnly? to) =>
        to is { } day && day < DateOnly.MaxValue ? calendar.StartOf(day.AddDays(1)) : null;

    /// <summary>
    /// The number of the title that an event names (rule 4): an added title's own number, the title number in the
    /// removal of a copy, or the title of the copy that the library system still holds. A removed title has none, because
    /// its <c>titleId</c> is <c>null</c>.
    /// </summary>
    private static int? TitleNumberOf(LoggedEvent entry, IReadOnlyDictionary<int, HistoryCopy> copies) => entry.Kind switch
    {
        HistoryEventKind.TitleAdded or HistoryEventKind.CopyRemoved => entry.TitleNumber,
        HistoryEventKind.TitleRemoved => null,
        _ => entry.CopyNumber is { } number && copies.TryGetValue(number, out var copy) ? copy.TitleNumber : null,
    };

    /// <summary>
    /// The event as the client sees it (rule 4). The barcode of a removed copy is the one in its removal, and the title
    /// of a removed title is the one in its removal, without a <c>titleId</c>. Every other barcode and title comes from
    /// the copy and the title that the library system still holds, and is <c>null</c> when it no longer holds them.
    /// </summary>
    private static HistoryEventResponse ToResponse(
        LoggedEvent entry,
        IReadOnlyDictionary<int, HistoryCopy> copies,
        IReadOnlyDictionary<int, HistoryTitle> titles,
        IReadOnlyDictionary<int, HistoryPerson> patrons)
    {
        var copy = entry.Kind != HistoryEventKind.CopyRemoved && entry.CopyNumber is { } copyNumber
            ? copies.GetValueOrDefault(copyNumber)
            : null;
        var title = TitleNumberOf(entry, copies) is { } titleNumber ? titles.GetValueOrDefault(titleNumber) : null;
        var patron = entry.PatronNumber is { } patronNumber ? patrons.GetValueOrDefault(patronNumber) : null;
        return new HistoryEventResponse(
            entry.At,
            entry.Kind,
            title?.Number.ToString(CultureInfo.InvariantCulture),
            entry.Kind == HistoryEventKind.TitleRemoved ? entry.RemovedTitle : title?.Title,
            entry.Kind == HistoryEventKind.CopyRemoved ? entry.RemovedBarcode : copy?.Barcode,
            patron is null ? null : new HistoryPatronResponse(patron.Number.ToString(CultureInfo.InvariantCulture), patron.CardNumber, Name(patron)));
    }

    /// <summary>
    /// "{last name}, {first name}", or the one of them that the library system holds, or <c>null</c> when it holds
    /// neither (brief 034, step 2). A part that holds only white space is not held.
    /// </summary>
    private static string? Name(HistoryPerson patron)
    {
        var parts = new[] { patron.LastName, patron.FirstName }.Where(part => !string.IsNullOrWhiteSpace(part)).ToList();
        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    /// <summary>
    /// Reads the records of the distinct numbers among <paramref name="numbers"/> with one read, or makes no read when
    /// there are none. Returns them by number, or the error of brief 001 when the read failed.
    /// </summary>
    private static async Task<(IReadOnlyDictionary<int, TRecord> Found, ApplicationErrorDefinition? Error)> ReadAsync<TRecord>(
        IEnumerable<int?> numbers,
        Func<IReadOnlyCollection<int>, CancellationToken, Task<ListGatewayResult<TRecord>>> read,
        Func<TRecord, int> numberOf,
        CancellationToken cancellationToken)
    {
        var distinct = numbers.OfType<int>().Distinct().ToList();
        var found = new Dictionary<int, TRecord>();
        if (distinct.Count == 0)
        {
            return (found, null);
        }

        var result = await read(distinct, cancellationToken);
        if (!result.IsListed)
        {
            return (found, ListRules.ErrorOf(result.Outcome));
        }

        foreach (var record in result.Entries)
        {
            found.TryAdd(numberOf(record), record);
        }

        return (found, null);
    }

    private static ApplicationResult<HistoryPageResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<HistoryPageResponse>.Failure(
            new ApplicationError(definition, HistoryOperationNames.Search, new Dictionary<string, string>()));
}
