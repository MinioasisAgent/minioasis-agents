using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.History.Abstractions;
using Minioasis.Application.History.Models;
using Minioasis.Application.History.Results;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Koha.Authentication.Exceptions;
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
/// Reads the history from Koha (brief 034, part 3, and brief 035, part 3): one page of Koha's log with <c>listActionLogs</c>, and the items,
/// the biblios, and the patrons that a page names with <c>listItems</c>, <c>listBiblio</c>, and <c>listPatrons</c>, one
/// request each. It translates Koha's answers into outcomes (ER-010).
/// </summary>
/// <remarks>
/// The requests are built here and not by a generated client, because no focused contract has <c>listActionLogs</c>,
/// because the generated clients do not return Koha's <c>X-Total-Count</c>, and because Koha's contract gives the
/// answer 200 of <c>listBiblio</c> no schema. They go through the same <see cref="HttpClient"/> and handlers as the
/// generated clients, to the paths and with the parameters of <c>listActionLogs</c> and <c>listBiblio</c> in
/// <c>contracts/official_koha_openapi.json</c>, <c>listItems</c> in <c>contracts/items.openapi.json</c>, and
/// <c>listPatrons</c> in <c>contracts/patrons.openapi.json</c> (EX-001). The answers hold patrons' names and card
/// numbers, so no log line of this class holds an answer or a URL.
/// </remarks>
internal sealed partial class KohaHistoryAdapter(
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

    public async Task<HistoryLogGatewayResult> ReadLogAsync(HistoryQuery query, ListPage page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(page);

        var path = $"action_logs?q={Uri.EscapeDataString(Query(query).ToJsonString())}"
            + $"&_order_by={Uri.EscapeDataString(OrderBy(query.Order))}&{KohaPaging.Query(page)}";
        var (failure, status, result) = await ReadAsync(path, "listActionLogs", ReadLog, cancellationToken);
        return failure is null && result is not null
            ? result
            : HistoryLogGatewayResult.Failed(
                KohaFailureListOutcomeMapper.ToListOutcome(Failed(failure ?? KohaFailure.InvalidResponse, "listActionLogs", status)));
    }

    public Task<ListGatewayResult<HistoryCopy>> ReadCopiesAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken) =>
        ReadRecordsAsync("items", "item_id", "listItems", numbers, ReadCopy, cancellationToken);

    public Task<ListGatewayResult<HistoryTitle>> ReadTitlesAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken) =>
        ReadRecordsAsync("biblios", "biblio_id", "listBiblio", numbers, ReadTitle, cancellationToken);

    public Task<ListGatewayResult<HistoryPerson>> ReadPatronsAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken) =>
        ReadRecordsAsync("patrons", "patron_id", "listPatrons", numbers, ReadPerson, cancellationToken);

    private static string OrderBy(HistoryOrder order) => order switch
    {
        HistoryOrder.NewestFirst => NewestFirstOrder,
        HistoryOrder.OldestFirst => OldestFirstOrder,
        _ => throw new ArgumentOutOfRangeException(nameof(order), order, "No such order."),
    };

    /// <summary>
    /// The query of rules 2 and 3: the rows of any of the chosen events, or of every event when none is chosen, from
    /// <see cref="HistoryQuery.Since"/> and before <see cref="HistoryQuery.Before"/>. Koha filters before it counts and
    /// pages, so <c>X-Total-Count</c> counts only these rows (test Koha, 26.11, 2026-12-13).
    /// </summary>
    private static JsonObject Query(HistoryQuery query)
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

        return new JsonObject { ["-and"] = conditions };
    }

    /// <summary>
    /// The log rows of one choice of the filter (rule 3). A change of an item is a change of its lost status when its
    /// <c>diff</c> holds the column <c>"itemlost"</c>; Koha leaves an unchanged column out of <c>diff</c> (test Koha,
    /// 26.11, 2026-12-13).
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
    /// A JSON array of log rows, each an event as <see cref="KohaActionLogRow.Read"/> reads it, with Koha's count of all
    /// of them. A row that is no event means that Koha did not filter as rule 3 asks, so the answer is an invalid
    /// response (<c>null</c>), as is a missing count or one below the rows.
    /// </summary>
    private static HistoryLogGatewayResult? ReadLog(JsonElement rows, HttpResponseMessage response)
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
            ? HistoryLogGatewayResult.Listed(total, events)
            : null;
    }

    /// <summary>
    /// Reads the records whose <paramref name="key"/> is one of <paramref name="numbers"/>, all on one page. A record that
    /// <paramref name="read"/> cannot read makes the answer an invalid response.
    /// </summary>
    private async Task<ListGatewayResult<TRecord>> ReadRecordsAsync<TRecord>(
        string resource,
        string key,
        string operation,
        IReadOnlyCollection<int> numbers,
        Func<IReadOnlyDictionary<string, JsonElement>, TRecord?> read,
        CancellationToken cancellationToken)
        where TRecord : class
    {
        ArgumentNullException.ThrowIfNull(numbers);

        var query = new JsonObject { [key] = new JsonArray([.. numbers.Select(number => (JsonNode)number)]) };
        var path = $"{resource}?q={Uri.EscapeDataString(query.ToJsonString())}"
            + string.Create(CultureInfo.InvariantCulture, $"&_page=1&_per_page={numbers.Count}");
        var (failure, status, records) = await ReadAsync(
            path,
            operation,
            (array, _) =>
            {
                var found = new List<TRecord>();
                foreach (var element in array.EnumerateArray())
                {
                    if (element.ValueKind != JsonValueKind.Object || read(ReadableJson.Properties(element)) is not { } record)
                    {
                        return null;
                    }

                    found.Add(record);
                }

                return found;
            },
            cancellationToken);
        return failure is null && records is not null
            ? ListGatewayResult<TRecord>.Listed(records)
            : ListGatewayResult<TRecord>.Failed(
                KohaFailureListOutcomeMapper.ToListOutcome(Failed(failure ?? KohaFailure.InvalidResponse, operation, status)));
    }

    /// <summary>
    /// Sends one GET and reads Koha's JSON array with <paramref name="read"/>. Returns the failure and Koha's status when
    /// Koha did not answer 200, and no result when the answer is not a JSON array or <paramref name="read"/> refuses it.
    /// </summary>
    private async Task<(KohaFailure? Failure, int? Status, TResult? Result)> ReadAsync<TResult>(
        string path,
        string operation,
        Func<JsonElement, HttpResponseMessage, TResult?> read,
        CancellationToken cancellationToken)
        where TResult : class
    {
        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(options.Value.ApiBaseAddress, path));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            if (status != 200)
            {
                return (KohaStatusFailureMapper.ToFailure(status), status, null);
            }

            using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
            return answer?.RootElement is { ValueKind: JsonValueKind.Array } array && read(array, response) is { } result
                ? (null, status, result)
                : (KohaFailure.InvalidResponse, status, null);
        }
        catch (KohaAuthenticationException)
        {
            return (KohaFailure.AuthenticationFailed, null, null);
        }
        catch (HttpRequestException)
        {
            return (KohaFailure.Unavailable, null, null);
        }
        catch (TimeoutException)
        {
            return (KohaFailure.Unavailable, null, null);
        }
    }

    /// <summary>An item with a positive <c>item_id</c> and <c>biblio_id</c>; its <c>external_id</c> is the barcode.</summary>
    private static HistoryCopy? ReadCopy(IReadOnlyDictionary<string, JsonElement> item) =>
        PositiveNumber(item, "item_id") is { } number
        && PositiveNumber(item, "biblio_id") is { } titleNumber
        && TryOptionalText(item, "external_id", out var barcode)
            ? new HistoryCopy(number, barcode, titleNumber)
            : null;

    /// <summary>A biblio with a positive <c>biblio_id</c>; its <c>title</c> is <c>245 $a</c>.</summary>
    private static HistoryTitle? ReadTitle(IReadOnlyDictionary<string, JsonElement> biblio) =>
        PositiveNumber(biblio, "biblio_id") is { } number && TryOptionalText(biblio, "title", out var title)
            ? new HistoryTitle(number, title)
            : null;

    /// <summary>A patron with a positive <c>patron_id</c>, and its <c>cardnumber</c>, <c>firstname</c>, and <c>surname</c>.</summary>
    private static HistoryPerson? ReadPerson(IReadOnlyDictionary<string, JsonElement> patron) =>
        PositiveNumber(patron, "patron_id") is { } number
        && TryOptionalText(patron, "cardnumber", out var cardNumber)
        && TryOptionalText(patron, "firstname", out var firstName)
        && TryOptionalText(patron, "surname", out var lastName)
            ? new HistoryPerson(number, cardNumber, firstName, lastName)
            : null;

    private static int? PositiveNumber(IReadOnlyDictionary<string, JsonElement> properties, string name) =>
        properties.TryGetValue(name, out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt32(out var number)
        && number > 0
            ? number
            : null;

    /// <summary>
    /// A string, <c>null</c>, or a missing property; an empty string is <c>null</c>. Any other value, and a string that
    /// cannot be read as text, is not valid.
    /// </summary>
    private static bool TryOptionalText(IReadOnlyDictionary<string, JsonElement> properties, string name, out string? value)
    {
        value = null;
        if (!properties.TryGetValue(name, out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        var text = ReadableJson.Text(element);
        value = text is { Length: > 0 } ? text : null;
        return text is not null;
    }

    private KohaFailure Failed(KohaFailure failure, string operation, int? statusCode)
    {
        LogFailure(operation, KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode);
        return failure;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha {KohaOperation} failed in history.search: {ErrorCode}, Koha status {KohaStatus}.")]
    private partial void LogFailure(string kohaOperation, string errorCode, int? kohaStatus);
}
