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
/// Lists one page of the history in the chosen order (<c>searchHistory</c>, brief 034, part 3, brief 035, part 3, brief
/// 049, part 3, and brief 053, part 3). When a card number is given, its patron is found first. When a title or a barcode
/// filters, the matching copies are found next. The page of the log is read next; then, for that page's events only, the
/// copies, the titles, and the patrons that they name, with one read each. When a read fails, nothing is returned in
/// part.
/// </summary>
public sealed class SearchHistoryUseCase(IHistoryGateway gateway, LibraryCalendar calendar) : IUseCase<SearchHistoryRequest, HistoryPageResponse>
{
    /// <summary>The most values that <c>events</c> may hold (brief 055, part 3).</summary>
    private const int MaximumEvents = 9;

    /// <summary>The most characters that <c>cardNumber</c> may hold (brief 049, part 3).</summary>
    private const int MaximumCardNumberLength = 20;

    /// <summary>The most characters that <c>title</c> may hold (brief 053, part 3).</summary>
    private const int MaximumTitleLength = 100;

    /// <summary>The most characters that <c>barcode</c> may hold (brief 053, part 3).</summary>
    private const int MaximumBarcodeLength = 32;

    /// <summary>The most copies whose events are read (brief 053, rule 4).</summary>
    private const int MaximumCopies = 50;

    /// <summary>The values of <c>events</c> in the contract, and the events that each chooses (brief 034, step 4; brief 055, step 5).</summary>
    private static readonly Dictionary<string, HistoryEventFilter> Filters = new(StringComparer.Ordinal)
    {
        ["checkedOut"] = HistoryEventFilter.CheckedOut,
        ["returned"] = HistoryEventFilter.Returned,
        ["renewed"] = HistoryEventFilter.Renewed,
        ["titleAdded"] = HistoryEventFilter.TitleAdded,
        ["copyAdded"] = HistoryEventFilter.CopyAdded,
        ["lostOrFound"] = HistoryEventFilter.LostOrFound,
        ["withdrawnOrPutBack"] = HistoryEventFilter.WithdrawnOrPutBack,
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
        if (request.Events is null
            || request.Order is null
            || request.Page is not { } pageNumber
            || request.PageSize is not { } pageSize
            || request.Events.Count > MaximumEvents
            || request.CardNumber is { Length: > MaximumCardNumberLength }
            || request.Title is { Length: > MaximumTitleLength }
            || request.Barcode is { Length: > MaximumBarcodeLength }
            || request.Events.Any(text => text is null || !Filters.ContainsKey(text))
            || !Orders.TryGetValue(request.Order, out var order)
            || !TryReadDate(request.From, out var from)
            || !TryReadDate(request.To, out var to))
        {
            return Failure(RequestErrorDefinitions.InvalidRequest);
        }

        if (!ListPage.TryCreate(pageNumber, pageSize, out var page))
        {
            return Failure(HistoryErrorDefinitions.InvalidPage);
        }

        if (from > to)
        {
            return Failure(HistoryErrorDefinitions.InvalidDateRange);
        }

        // Brief 049, rule 1: a card number without the white space around it must be ASCII digits, and not empty.
        var cardNumber = request.CardNumber?.Trim();
        if (cardNumber is not null && (cardNumber.Length == 0 || !cardNumber.All(char.IsAsciiDigit)))
        {
            return Failure(HistoryErrorDefinitions.InvalidCardNumber);
        }

        // Brief 049, rule 2: the card number without its leading zeros, as the Patrons list matches it (brief 006, rule
        // 2.1). Only zeros leave no card number, which no patron has.
        int? patronNumber = null;
        if (cardNumber is not null)
        {
            var withoutZeros = cardNumber.TrimStart('0');
            patronNumber = withoutZeros.Length == 0 ? null : await gateway.FindPatronAsync(withoutZeros, cancellationToken);
            if (patronNumber is null)
            {
                return Failure(HistoryErrorDefinitions.PatronNotFound);
            }
        }

        // Brief 053, rules 1 to 4: the words of the title, split at white space, and the barcode without the white space
        // around it. Without either, no copy is read. One more copy than the limit is asked for, to tell "too many".
        string[] titleWords = request.Title?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) ?? [];
        var barcode = request.Barcode?.Trim() is { Length: > 0 } trimmed ? trimmed : null;
        IReadOnlyList<int>? copyNumbers = null;
        if (titleWords.Length > 0 || barcode is not null)
        {
            copyNumbers = await gateway.FindCopiesAsync(titleWords, barcode, MaximumCopies + 1, cancellationToken);
            if (copyNumbers.Count == 0)
            {
                return Failure(HistoryErrorDefinitions.CopyNotFound);
            }

            if (copyNumbers.Count > MaximumCopies)
            {
                return Failure(HistoryErrorDefinitions.TooManyCopies);
            }
        }

        // The chosen events are each taken once (rule 1), in the order of HistoryEventFilter; none chooses every event.
        IReadOnlyList<HistoryEventFilter> events = [.. request.Events.Select(text => Filters[text!]).Distinct().Order()];

        // Rule 2: the start of from and the start of the day after to, in the library's time zone. The first and the
        // last day that a date can name set no limit, because no event lies beyond them and the moment may not be one
        // that can be written.
        DateTimeOffset? since = from is { } first && first > DateOnly.MinValue ? calendar.StartOf(first) : null;
        DateTimeOffset? before = to is { } last && last < DateOnly.MaxValue ? calendar.StartOf(last.AddDays(1)) : null;
        var log = await gateway.ReadLogAsync(new HistoryQuery(events, order, since, before, patronNumber, copyNumbers), page, cancellationToken);
        var entries = log.Entries;
        var copies = await ReadAsync(
            entries.Where(entry => entry.Kind != HistoryEventKind.CopyRemoved).Select(entry => entry.CopyNumber),
            gateway.ReadCopiesAsync,
            copy => copy.Number,
            cancellationToken);

        var titles = await ReadAsync(
            entries.Select(entry => TitleNumberOf(entry, copies)),
            gateway.ReadTitlesAsync,
            title => title.Number,
            cancellationToken);

        var patrons = await ReadAsync(
            entries.Select(entry => entry.PatronNumber),
            gateway.ReadPatronsAsync,
            patron => patron.Number,
            cancellationToken);

        return ApplicationResult<HistoryPageResponse>.Success(new HistoryPageResponse(
            log.Total,
            [.. entries.Select(entry => ToResponse(entry, copies, titles, patrons))]));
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

        // "{first name} {last name}", or the one of them that the library system holds, or null when it holds neither
        // (brief 049, rule 4). A part that holds only white space is not held.
        var parts = new[] { patron?.FirstName, patron?.LastName }.Where(part => !string.IsNullOrWhiteSpace(part)).ToList();
        var name = parts.Count == 0 ? null : string.Join(' ', parts);
        return new HistoryEventResponse(
            entry.At,
            entry.Kind,
            title?.Number.ToString(CultureInfo.InvariantCulture),
            entry.Kind == HistoryEventKind.TitleRemoved ? entry.RemovedTitle : title?.Title,
            entry.Kind == HistoryEventKind.CopyRemoved ? entry.RemovedBarcode : copy?.Barcode,
            patron is null ? null : new HistoryPatronResponse(patron.Number.ToString(CultureInfo.InvariantCulture), patron.CardNumber, name));
    }

    /// <summary>
    /// Reads the records of the distinct numbers among <paramref name="numbers"/> with one read, or makes no read when
    /// there are none. Returns them by number.
    /// </summary>
    private static async Task<IReadOnlyDictionary<int, TRecord>> ReadAsync<TRecord>(
        IEnumerable<int?> numbers,
        Func<IReadOnlyCollection<int>, CancellationToken, Task<IReadOnlyList<TRecord>>> read,
        Func<TRecord, int> numberOf,
        CancellationToken cancellationToken)
    {
        var distinct = numbers.OfType<int>().Distinct().ToList();
        var found = new Dictionary<int, TRecord>();
        if (distinct.Count == 0)
        {
            return found;
        }

        foreach (var record in await read(distinct, cancellationToken))
        {
            found.TryAdd(numberOf(record), record);
        }

        return found;
    }

    private static ApplicationResult<HistoryPageResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<HistoryPageResponse>.Failure(
            new ApplicationError(definition, new Dictionary<string, string>()));
}
