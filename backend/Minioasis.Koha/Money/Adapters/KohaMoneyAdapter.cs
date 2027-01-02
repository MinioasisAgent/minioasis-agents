using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.History.Models;
using Minioasis.Application.Money.Abstractions;
using Minioasis.Application.Money.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Koha.Patrons.Adapters;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Money.Adapters;

/// <summary>
/// Reads the money entries from Koha's log with <c>listActionLogs</c>, and the patrons of a page with
/// <c>listPatrons</c> and the embed <c>account_balance</c> (brief 061, part 3), and translates Koha's answers (ER-010).
/// </summary>
/// <remarks>
/// The requests are built here and not by a generated client, because no focused contract has <c>listActionLogs</c> and
/// the generated clients do not return Koha's <c>X-Total-Count</c>. They use the paths and the parameters of
/// <c>listActionLogs</c> and <c>listPatrons</c> in <c>contracts/official_koha_openapi.json</c> (EX-001). The answers hold
/// notes, names, and card numbers, so no log line of this class holds an answer.
/// </remarks>
internal sealed class KohaMoneyAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaMoneyAdapter> logger) : IMoneyGateway
{
    /// <summary>
    /// The most rows that one request asks for. The test Koha (26.11, 2027-01-01) sent 3,000 rows in 2.9 seconds, so each
    /// request stays well below the limit of 10 seconds, however long the log grows.
    /// </summary>
    internal const int RowsPerRequest = 3000;

    private const string ReadLog = "listActionLogs in money";
    private const string ReadPatrons = "listPatrons in money";

    /// <summary>Koha's format of a date-time in <c>q</c>, as <see cref="History.Adapters.KohaHistoryAdapter"/> sends it.</summary>
    private const string MomentFormat = "yyyy-MM-dd'T'HH:mm:sszzz";

    private const string AccountBalance = "account_balance";

    public Task<IReadOnlyList<LoggedMoneyEntry>> ReadEntriesAsync(
        DateTimeOffset? since,
        DateTimeOffset? before,
        CancellationToken cancellationToken)
    {
        var ofPeriod = new JsonObject { ["info"] = Names(MoneyEntryTypes.All) };
        if (since is { } first)
        {
            ofPeriod["timestamp"] = new JsonObject { [">="] = Moment(first) };
        }

        var wanted = new JsonObject
        {
            ["-or"] = new JsonArray(ofPeriod, new JsonObject { ["info"] = Names(MoneyEntryTypes.DepositMovements) }),
        };
        return ReadRowsAsync(wanted, before, cancellationToken);
    }

    public Task<IReadOnlyList<LoggedMoneyEntry>> ReadDepositMovementsAsync(DateTimeOffset? before, CancellationToken cancellationToken) =>
        ReadRowsAsync(new JsonObject { ["info"] = Names(MoneyEntryTypes.DepositMovements) }, before, cancellationToken);

    /// <summary>
    /// Reads the patrons whose <c>patron_id</c> is one of <paramref name="numbers"/>, all on one page. With an embed, a
    /// column of the patron is named with <c>me.</c> (test Koha, 26.11, 2026-12-10). A patron without a positive
    /// <c>patron_id</c> or a number <c>account_balance</c> makes the answer an invalid response; <c>null</c> is a balance
    /// of 0, as in the Patrons list.
    /// </summary>
    public async Task<IReadOnlyList<MoneyPerson>> ReadPatronsAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken)
    {
        var query = new JsonObject { ["me.patron_id"] = new JsonArray([.. numbers.Select(number => (JsonNode)number)]) };
        using var request = Get(string.Create(
            CultureInfo.InvariantCulture,
            $"patrons?q={Uri.EscapeDataString(query.ToJsonString())}&_page=1&_per_page={numbers.Count}"));
        request.Headers.Add("x-koha-embed", AccountBalance);
        using var response = await SendAsync(request, ReadPatrons, cancellationToken);
        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } patrons)
        {
            throw KohaFailures.InvalidAnswer(logger, ReadPatrons, (int)response.StatusCode);
        }

        var found = new List<MoneyPerson>();
        foreach (var patron in patrons.EnumerateArray())
        {
            if (patron.ValueKind != JsonValueKind.Object
                || !patron.TryGetProperty("patron_id", out var id)
                || id.ValueKind != JsonValueKind.Number
                || !id.TryGetInt32(out var number)
                || number <= 0
                || !patron.TryGetProperty(AccountBalance, out var balance)
                || !TryReadBalance(balance, out var amount))
            {
                throw KohaFailures.InvalidAnswer(logger, ReadPatrons, (int)response.StatusCode);
            }

            found.Add(new MoneyPerson(
                new HistoryPerson(
                    number,
                    KohaPatronJson.Text(patron, "cardnumber"),
                    KohaPatronJson.Text(patron, "firstname"),
                    KohaPatronJson.Text(patron, "surname")),
                amount));
        }

        return found;
    }

    /// <summary>
    /// A condition that <c>info</c> holds one of the types as a whole word, in any quotation marks. It may match a word in
    /// a note too, and <see cref="KohaMoneyLogRow"/> then passes the row over; but it matches every row of these types.
    /// Koha writes <c>create_DEPOSIT</c> beside <c>DEPOSIT</c>, so a letter or an underscore next to the type is no match.
    /// </summary>
    private static JsonObject Names(IReadOnlyList<string> types) =>
        new()
        {
            ["-regexp"] = $"[^[:alnum:]_]({string.Join('|', types)})[^[:alnum:]_]"
        };

    private static string Moment(DateTimeOffset moment) => moment.ToString(MomentFormat, CultureInfo.InvariantCulture);

    private static bool TryReadBalance(JsonElement balance, out decimal amount)
    {
        amount = 0m;
        return balance.ValueKind == JsonValueKind.Null
            || (balance.ValueKind == JsonValueKind.Number && balance.TryGetDecimal(out amount));
    }

    /// <summary>
    /// Reads every row of the module <c>FINES</c> and the action <c>CREATE</c> that matches <paramref name="wanted"/>
    /// before <paramref name="before"/>, the oldest first. Each request asks for the rows after the last one read, so that
    /// a row which Koha adds meanwhile moves no other row, and a lower page limit of Koha loses none: Koha's
    /// <c>X-Total-Count</c> says how many rows are left, and the reading ends only when none is.
    /// </summary>
    private async Task<IReadOnlyList<LoggedMoneyEntry>> ReadRowsAsync(JsonObject wanted, DateTimeOffset? before, CancellationToken cancellationToken)
    {
        var entries = new List<LoggedMoneyEntry>();
        var lastRow = 0L;
        while (true)
        {
            var conditions = new JsonArray(
                new JsonObject
                {
                    ["module"] = "FINES",
                    ["action"] = "CREATE",
                    ["action_id"] = new JsonObject { [">"] = lastRow },
                },
                wanted.DeepClone());
            if (before is { } end)
            {
                conditions.Add(new JsonObject { ["timestamp"] = new JsonObject { ["<"] = Moment(end) } });
            }

            using var request = Get(string.Create(
                CultureInfo.InvariantCulture,
                $"action_logs?q={Uri.EscapeDataString(new JsonObject { ["-and"] = conditions }.ToJsonString())}&_order_by=%2Baction_id&_page=1&_per_page={RowsPerRequest}"));
            using var response = await SendAsync(request, ReadLog, cancellationToken);
            using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
            var status = (int)response.StatusCode;
            if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } rows
                || KohaPaging.TotalCount(response) is not { } left
                || left < rows.GetArrayLength()
                || (left > 0 && rows.GetArrayLength() == 0))
            {
                throw KohaFailures.InvalidAnswer(logger, ReadLog, status);
            }

            foreach (var row in rows.EnumerateArray())
            {
                if (row.ValueKind != JsonValueKind.Object
                    || !row.TryGetProperty("action_id", out var id)
                    || id.ValueKind != JsonValueKind.Number
                    || !id.TryGetInt64(out var number)
                    || number <= lastRow)
                {
                    throw KohaFailures.InvalidAnswer(logger, ReadLog, status);
                }

                if (!KohaMoneyLogRow.TryRead(row, out var entry))
                {
                    // The number lets the maintainer find the row. Its text holds a note, so it is not logged.
                    throw KohaFailures.InvalidAnswer(logger, string.Create(CultureInfo.InvariantCulture, $"{ReadLog}, row {number},"), status);
                }

                if (entry is not null)
                {
                    entries.Add(entry);
                }

                lastRow = number;
            }

            if (left == rows.GetArrayLength())
            {
                return entries;
            }
        }
    }

    private HttpRequestMessage Get(string path)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, new Uri(options.Value.ApiBaseAddress, path));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return request;
    }

    /// <summary>Sends the request. An answer other than 200 is a <see cref="KohaFailedException"/>.</summary>
    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, string operation, CancellationToken cancellationToken)
    {
        var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        if (status == 200)
        {
            return response;
        }

        response.Dispose();
        throw KohaFailures.Status(logger, operation, status);
    }
}
