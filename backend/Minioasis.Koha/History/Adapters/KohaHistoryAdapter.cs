using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.History.Abstractions;
using Minioasis.Application.History.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.History.Adapters;

/// <summary>
/// Reads the history from Koha (brief 034, part 3, brief 035, part 3, brief 049, part 3, and brief 053, part 3): one page
/// of Koha's log with <c>listActionLogs</c>, the items, the biblios, and the patrons that a page names with
/// <c>listItems</c>, <c>listBiblio</c>, and <c>listPatrons</c>, one request each, the patron of a card number with
/// <c>listPatrons</c>, and the items of a title and a barcode with <c>listItems</c>. It translates Koha's answers
/// (ER-010).
/// </summary>
/// <remarks>
/// The requests are built here and not by a generated client, because no focused contract has <c>listActionLogs</c>,
/// because the generated clients do not return Koha's <c>X-Total-Count</c>, and because Koha's contract gives the
/// answer 200 of <c>listBiblio</c> no schema. They go through the same <see cref="HttpClient"/> and handlers as the
/// generated clients, to the paths and with the parameters of <c>listActionLogs</c> and <c>listBiblio</c> in
/// <c>contracts/official_koha_openapi.json</c>, <c>listItems</c> in <c>contracts/items.openapi.json</c>, and
/// <c>listPatrons</c> in <c>contracts/patrons.openapi.json</c> (EX-001). The answers hold patrons' names and card
/// numbers, and a request can hold a card number, a title, or a barcode, so no log line of this class holds an answer or
/// a URL.
/// </remarks>
internal sealed class KohaHistoryAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaHistoryAdapter> logger) : IHistoryGateway
{
    /// <summary>Koha's newest log row first; the number grows with each row (brief 034, part 3).</summary>
    private const string NewestFirstOrder = "-action_id";

    /// <summary>Koha's oldest log row first (brief 035, part 3).</summary>
    private const string OldestFirstOrder = "+action_id";

    /// <summary>
    /// Koha's format of a date-time in <c>q</c>: RFC 3339 with an offset. Koha answers 400 <c>bad_parameter</c> to a date
    /// alone on <c>timestamp</c>, and compares a date-time with an offset as the moment it names (test Koha, 26.11,
    /// 2026-12-13).
    /// </summary>
    private const string MomentFormat = "yyyy-MM-dd'T'HH:mm:sszzz";

    /// <summary>
    /// The header that makes Koha join an item's biblio, without which <c>q</c> on <c>biblio.title</c> gives 500 (test
    /// Koha, 26.11, 2026-12-21).
    /// </summary>
    private const string EmbedHeader = "x-koha-embed";

    /// <summary>
    /// Reads one page of the rows of rules 2 and 3: the rows of any of the chosen events, or of every event when none is
    /// chosen, from <see cref="HistoryQuery.Since"/> and before <see cref="HistoryQuery.Before"/>. Koha filters before it
    /// counts and pages, so <c>X-Total-Count</c> counts only these rows (test Koha, 26.11, 2026-12-13). With
    /// <see cref="HistoryQuery.PatronNumber"/>, a row must also be of the module <c>CIRCULATION</c> with the patron's
    /// number in <c>object</c>, because a row of a title or a copy holds that title's or copy's number in <c>object</c>,
    /// and it can equal the patron's (brief 049, rule 3). With <see cref="HistoryQuery.CopyNumbers"/>, a row must also be
    /// a row of one of the copies (brief 053, rule 5). Each row must be an event as <see cref="KohaActionLogRow.Read"/>
    /// reads it: a row that is no event means that Koha did not filter
    /// as rule 3 asks, so the answer is an invalid response, as is a missing count or one below the rows.
    /// </summary>
    public Task<ListedPage<LoggedEvent>> ReadLogAsync(HistoryQuery query, ListPage page, CancellationToken cancellationToken)
    {
        IReadOnlyList<HistoryEventFilter> chosen = query.Events.Count == 0 ? Enum.GetValues<HistoryEventFilter>() : query.Events;
        var conditions = new JsonArray(new JsonObject { ["-or"] = new JsonArray([.. chosen.Select(Rows)]) });
        var moment = new JsonObject();
        if (query.Since is { } since)
        {
            moment[">="] = since.ToString(MomentFormat, CultureInfo.InvariantCulture);
        }

        if (query.Before is { } before)
        {
            moment["<"] = before.ToString(MomentFormat, CultureInfo.InvariantCulture);
        }

        if (moment.Count > 0)
        {
            conditions.Add(new JsonObject { ["timestamp"] = moment });
        }

        if (query.PatronNumber is { } patronNumber)
        {
            conditions.Add(new JsonObject { ["module"] = "CIRCULATION", ["object"] = patronNumber });
        }

        if (query.CopyNumbers is { } copyNumbers)
        {
            conditions.Add(RowsOfCopies(copyNumbers));
        }

        var order = query.Order switch
        {
            HistoryOrder.NewestFirst => NewestFirstOrder,
            HistoryOrder.OldestFirst => OldestFirstOrder,
            _ => throw new ArgumentOutOfRangeException(nameof(query), query.Order, "No such order."),
        };
        var path = $"action_logs?q={Uri.EscapeDataString(new JsonObject { ["-and"] = conditions }.ToJsonString())}"
            + $"&_order_by={Uri.EscapeDataString(order)}&{KohaPaging.Query(page)}";
        return ReadAsync(
            path,
            "listActionLogs",
            (rows, response) =>
            {
                var events = new List<LoggedEvent>();
                foreach (var row in rows.EnumerateArray())
                {
                    if (KohaActionLogRow.Read(row) is not { } entry)
                    {
                        return null;
                    }

                    events.Add(entry);
                }

                return KohaPaging.TotalCount(response) is { } total && total >= events.Count
                    ? new ListedPage<LoggedEvent>(total, events)
                    : null;
            },
            cancellationToken);
    }

    /// <summary>An item with a positive <c>item_id</c> and <c>biblio_id</c>; its <c>external_id</c> is the barcode.</summary>
    public Task<IReadOnlyList<HistoryCopy>> ReadCopiesAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken) =>
        ReadRecordsAsync(
            "items",
            "item_id",
            "listItems",
            numbers,
            item => PositiveNumber(item, "item_id") is { } number
                && PositiveNumber(item, "biblio_id") is { } titleNumber
                && TryOptionalText(item, "external_id", out var barcode)
                    ? new HistoryCopy(number, barcode, titleNumber)
                    : null,
            cancellationToken);

    /// <summary>A biblio with a positive <c>biblio_id</c>; its <c>title</c> is <c>245 $a</c>.</summary>
    public Task<IReadOnlyList<HistoryTitle>> ReadTitlesAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken) =>
        ReadRecordsAsync(
            "biblios",
            "biblio_id",
            "listBiblio",
            numbers,
            biblio => PositiveNumber(biblio, "biblio_id") is { } number && TryOptionalText(biblio, "title", out var title)
                ? new HistoryTitle(number, title)
                : null,
            cancellationToken);

    /// <summary>A patron with a positive <c>patron_id</c>, and its <c>cardnumber</c>, <c>firstname</c>, and <c>surname</c>.</summary>
    public Task<IReadOnlyList<HistoryPerson>> ReadPatronsAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken) =>
        ReadRecordsAsync(
            "patrons",
            "patron_id",
            "listPatrons",
            numbers,
            patron => PositiveNumber(patron, "patron_id") is { } number
                && TryOptionalText(patron, "cardnumber", out var cardNumber)
                && TryOptionalText(patron, "firstname", out var firstName)
                && TryOptionalText(patron, "surname", out var lastName)
                    ? new HistoryPerson(number, cardNumber, firstName, lastName)
                    : null,
            cancellationToken);

    /// <summary>
    /// Reads the patron whose <c>cardnumber</c> equals <paramref name="cardNumber"/>. Koha compares the whole card
    /// number, so <c>"01"</c> does not find card <c>1</c> (test Koha, 26.11, 2026-12-21), and it keeps card numbers
    /// unique (brief 047, rule 5), so one patron is asked for. A patron without a positive <c>patron_id</c> makes the
    /// answer an invalid response.
    /// </summary>
    public async Task<int?> FindPatronAsync(string cardNumber, CancellationToken cancellationToken)
    {
        var query = new JsonObject { ["me.cardnumber"] = cardNumber };
        var path = $"patrons?q={Uri.EscapeDataString(query.ToJsonString())}&_page=1&_per_page=1";
        var found = await ReadAsync<List<int>>(
            path,
            "listPatrons",
            (array, _) =>
            {
                var numbers = new List<int>();
                foreach (var element in array.EnumerateArray())
                {
                    if (element.ValueKind != JsonValueKind.Object || PositiveNumber(element, "patron_id") is not { } number)
                    {
                        return null;
                    }

                    numbers.Add(number);
                }

                return numbers;
            },
            cancellationToken);
        return found.Count == 0 ? null : found[0];
    }

    /// <summary>
    /// Reads at most <paramref name="limit"/> items whose biblio's <c>title</c> contains each word, with
    /// <see cref="KohaQuery.Contains"/>, and whose <c>external_id</c> equals <paramref name="barcode"/>. Koha compares
    /// both without regard to letter case (test Koha, 26.11, 2026-12-21). An item without a positive <c>item_id</c> makes
    /// the answer an invalid response.
    /// </summary>
    public Task<IReadOnlyList<int>> FindCopiesAsync(
        IReadOnlyList<string> titleWords,
        string? barcode,
        int limit,
        CancellationToken cancellationToken)
    {
        var conditions = new JsonArray([.. titleWords.Select(word => (JsonNode)new JsonObject { ["biblio.title"] = KohaQuery.Contains(word) })]);
        if (barcode is not null)
        {
            conditions.Add(new JsonObject { ["external_id"] = barcode });
        }

        var path = $"items?q={Uri.EscapeDataString(new JsonObject { ["-and"] = conditions }.ToJsonString())}"
            + string.Create(CultureInfo.InvariantCulture, $"&_page=1&_per_page={limit}");
        return ReadAsync<IReadOnlyList<int>>(
            path,
            "listItems",
            (array, _) =>
            {
                var numbers = new List<int>();
                foreach (var element in array.EnumerateArray())
                {
                    if (element.ValueKind != JsonValueKind.Object || PositiveNumber(element, "item_id") is not { } number)
                    {
                        return null;
                    }

                    numbers.Add(number);
                }

                return numbers;
            },
            cancellationToken,
            embed: "biblio");
    }

    /// <summary>
    /// The log rows of the copies (brief 053, rule 5): a checkout or a renewal whose <c>info</c> ends with the copy's
    /// <c>itemnumber</c>, a return whose <c>info</c> is the copy's number, and a row of the module <c>CATALOGUING</c>
    /// about an item whose <c>object</c> is the copy's number. The module is needed because a row of a biblio holds the
    /// biblio's number in <c>object</c>, which can equal a copy's.
    /// </summary>
    private static JsonObject RowsOfCopies(IReadOnlyList<int> numbers) => new()
    {
        ["-or"] = new JsonArray(
            new JsonObject
            {
                ["module"] = "CIRCULATION",
                ["action"] = new JsonArray("ISSUE", "RENEWAL"),
                ["info"] = CirculationCopies(numbers),
            },
            new JsonObject
            {
                ["module"] = "CIRCULATION",
                ["action"] = "RETURN",
                ["info"] = new JsonArray([.. numbers.Select(number => (JsonNode)number.ToString(CultureInfo.InvariantCulture))]),
            },
            new JsonObject
            {
                ["module"] = "CATALOGUING",
                ["info"] = new JsonObject { ["-like"] = "item%" },
                ["object"] = new JsonArray([.. numbers.Select(number => (JsonNode)number)]),
            }),
    };

    /// <summary>
    /// A <c>-regexp</c> condition that <c>info</c> of a checkout or a renewal holds <c>"itemnumber" : {number}</c> for one
    /// of <paramref name="numbers"/>, followed by any white space and then a comma or a closing brace. Koha writes this
    /// <c>info</c> as JSON with <c>"itemnumber" : {number}</c> (test Koha, 26.11, 2026-12-21). The comma or the brace
    /// ends the number, so that copy 7 does not match <c>"itemnumber" : 70</c>; the key may stand anywhere in
    /// <c>info</c>, so that a key after it does not hide the row. One expression keeps the address short for 50 copies
    /// (brief 053, decision 4).
    /// </summary>
    internal static JsonObject CirculationCopies(IReadOnlyList<int> numbers)
    {
        var alternatives = string.Join('|', numbers.Select(number => number.ToString(CultureInfo.InvariantCulture)));
        return new JsonObject { ["-regexp"] = $"\"itemnumber\" : ({alternatives})[[:space:]]*[,}}]" };
    }

    /// <summary>
    /// The log rows of one choice of the filter (rule 3). A change of an item is a change of its lost status when its
    /// <c>diff</c> holds the column <c>"itemlost"</c>; Koha leaves an unchanged column out of <c>diff</c> (test Koha,
    /// 26.11, 2026-12-13). It is a withdrawal or a putting back when its <c>diff</c> holds the column
    /// <c>"withdrawn":{</c> and not also <c>"itemlost"</c>, because a row that changes both is "Marked lost" or "Marked
    /// found" (brief 055, rule 4). The brace is needed because Koha compares without regard to letter case: a changed
    /// shelf mark "Withdrawn" gives <c>"N":"Withdrawn"</c>, which <c>"withdrawn"</c> alone would match although the row is
    /// no event. Koha writes <c>diff</c> as compact JSON, so a changed column is always its name, a colon, and a brace
    /// (test Koha, 26.11, 2026-12-23).
    /// </summary>
    private static JsonObject Rows(HistoryEventFilter filter) => filter switch
    {
        HistoryEventFilter.CheckedOut => Row("CIRCULATION", "ISSUE"),
        HistoryEventFilter.Returned => Row("CIRCULATION", "RETURN"),
        HistoryEventFilter.Renewed => Row("CIRCULATION", "RENEWAL"),
        HistoryEventFilter.TitleAdded => Row("CATALOGUING", "ADD", new JsonObject { ["-like"] = "biblio%" }),
        HistoryEventFilter.CopyAdded => Row("CATALOGUING", "ADD", "item"),
        HistoryEventFilter.LostOrFound => new JsonObject
        {
            ["module"] = "CATALOGUING",
            ["action"] = "MODIFY",
            ["info"] = new JsonObject { ["-like"] = "item%" },
            ["diff"] = new JsonObject { ["-like"] = "%\"itemlost\"%" },
        },
        HistoryEventFilter.WithdrawnOrPutBack => new JsonObject
        {
            ["module"] = "CATALOGUING",
            ["action"] = "MODIFY",
            ["info"] = new JsonObject { ["-like"] = "item%" },
            ["diff"] = new JsonArray(
                "-and",
                new JsonObject { ["-like"] = "%\"withdrawn\":{%" },
                new JsonObject { ["-not_like"] = "%\"itemlost\"%" }),
        },
        HistoryEventFilter.CopyRemoved => Row("CATALOGUING", "DELETE", "item"),
        HistoryEventFilter.TitleRemoved => Row("CATALOGUING", "DELETE", new JsonObject { ["-like"] = "biblio%" }),
        _ => throw new ArgumentOutOfRangeException(nameof(filter), filter, "No such choice of event."),
    };

    private static JsonObject Row(string module, string action, JsonNode? info = null)
    {
        var row = new JsonObject { ["module"] = module, ["action"] = action };
        if (info is not null)
        {
            row["info"] = info;
        }

        return row;
    }

    /// <summary>
    /// Reads the records whose <paramref name="key"/> is one of <paramref name="numbers"/>, all on one page. A record that
    /// <paramref name="read"/> cannot read makes the answer an invalid response.
    /// </summary>
    private async Task<IReadOnlyList<TRecord>> ReadRecordsAsync<TRecord>(
        string resource,
        string key,
        string operation,
        IReadOnlyCollection<int> numbers,
        Func<JsonElement, TRecord?> read,
        CancellationToken cancellationToken)
        where TRecord : class
    {
        var query = new JsonObject { [key] = new JsonArray([.. numbers.Select(number => (JsonNode)number)]) };
        var path = $"{resource}?q={Uri.EscapeDataString(query.ToJsonString())}"
            + string.Create(CultureInfo.InvariantCulture, $"&_page=1&_per_page={numbers.Count}");
        return await ReadAsync<List<TRecord>>(
            path,
            operation,
            (array, _) =>
            {
                var found = new List<TRecord>();
                foreach (var element in array.EnumerateArray())
                {
                    if (element.ValueKind != JsonValueKind.Object || read(element) is not { } record)
                    {
                        return null;
                    }

                    found.Add(record);
                }

                return found;
            },
            cancellationToken);
    }

    /// <summary>
    /// Sends one GET, with <paramref name="embed"/> in <c>x-koha-embed</c> when it is given, and reads Koha's JSON array
    /// with <paramref name="read"/>. An answer other than 200, and an answer
    /// that is not a JSON array or that <paramref name="read"/> refuses, is a <see cref="KohaFailedException"/>.
    /// </summary>
    private async Task<TResult> ReadAsync<TResult>(
        string path,
        string operation,
        Func<JsonElement, HttpResponseMessage, TResult?> read,
        CancellationToken cancellationToken,
        string? embed = null)
        where TResult : class
    {
        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(options.Value.ApiBaseAddress, path));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (embed is not null)
        {
            request.Headers.Add(EmbedHeader, embed);
        }

        using var response = await client.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        if (status != 200)
        {
            throw KohaFailures.Status(logger, Operation(operation), status);
        }

        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        return answer?.RootElement is { ValueKind: JsonValueKind.Array } array && read(array, response) is { } result
            ? result
            : throw KohaFailures.InvalidAnswer(logger, Operation(operation), status);
    }

    private static int? PositiveNumber(JsonElement properties, string name) =>
        properties.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt32(out var number)
        && number > 0
            ? number
            : null;

    /// <summary>
    /// A string, <c>null</c>, or a missing property; an empty string is <c>null</c>. Any other value is not valid.
    /// </summary>
    private static bool TryOptionalText(JsonElement properties, string name, out string? value)
    {
        value = null;
        if (!properties.TryGetProperty(name, out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (element.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        var text = element.GetString();
        value = text is { Length: > 0 } ? text : null;
        return true;
    }

    /// <summary>
    /// How a log line names a call of this class. It names no route, because the Telegram links also read patrons here
    /// (brief 062, part 3).
    /// </summary>
    private static string Operation(string kohaOperation) => $"{kohaOperation} in the history adapter";
}
