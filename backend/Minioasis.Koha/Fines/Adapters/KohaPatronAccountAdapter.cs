using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Koha.Loans.Adapters;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Fines.Adapters;

/// <summary>
/// Reads a patron's account from Koha and records a payment or a waiver in it (brief 022, part 3), and translates
/// Koha's answers (ER-010).
/// </summary>
/// <remarks>
/// The requests are built here and not by the generated client, so that each body has exactly the properties of
/// rules 4 and 5, the date-times keep Koha's offset from UTC, and the list answers can be read with Koha's
/// <c>X-Total-Count</c> header. A read of every owed charge or of every unreturned fine filters with <c>q</c> and asks
/// for one page of all lines (<c>_per_page=-1</c>). The filter key of the debit type is <c>type</c>, because Koha
/// answers 500 to <c>debit_type</c> (test Koha, 26.11, 2026-12-15). The paths, parameters, and bodies come from <c>getPatronAccount</c>,
/// <c>listPatronDebits</c>, <c>getPatronDebit</c>, <c>listPatronCredits</c>, and <c>addPatronCredit</c> in
/// <c>contracts/patrons.openapi.json</c>, and from <c>listItems</c> in <c>contracts/items.openapi.json</c> (EX-001).
/// A write is sent one time and never repeated (EX-010).
/// </remarks>
internal sealed class KohaPatronAccountAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaPatronAccountAdapter> logger) : IPatronAccountGateway
{
    private const string ChargeOrder = "-amount_outstanding,-date,-account_line_id";
    private const string CreditOrder = "-date,-account_line_id";

    /// <summary>Koha's filter of the charges that still owe something (brief 037, rule 5).</summary>
    private const string OwedFilter = """{"amount_outstanding":{">":0}}""";

    /// <summary>Koha's filter of the overdue fines whose book has not been returned (brief 037, rule 4).</summary>
    private const string UnreturnedFineFilter = """{"type":"OVERDUE","status":"UNRETURNED"}""";

    public Task<PatronAccount> ReadAccountAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);
        return ReadAsync(
            "getPatronAccount",
            $"patrons/{patronId}/account",
            (_, answer) => ReadAccount(answer),
            cancellationToken);
    }

    public async Task<ListedPage<AccountCharge>> ListChargesAsync(
        PatronId patronId,
        ListPage page,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);
        ArgumentNullException.ThrowIfNull(page);

        var debits = await ReadAsync(
            "listPatronDebits",
            $"patrons/{patronId}/account/debits?{KohaPaging.Query(page)}&_order_by={ChargeOrder}",
            (response, answer) => ReadPage(response, answer, ReadDebit),
            cancellationToken);
        List<int> itemIds = [.. debits.Entries.Select(debit => debit.ItemId).OfType<int>().Distinct()];
        var items = new Dictionary<int, KohaLoanItem>();
        if (itemIds.Count > 0)
        {
            items = await ReadAsync(
                "listItems",
                $"items?q={Uri.EscapeDataString(new JsonObject { ["item_id"] = new JsonArray([.. itemIds.Select(id => (JsonNode)id)]) }.ToJsonString())}&_per_page={itemIds.Count}",
                (_, answer) => ReadItems(answer),
                cancellationToken,
                embed: "biblio");
        }

        return new ListedPage<AccountCharge>(
            debits.Total,
            [
                .. debits.Entries.Select(debit =>
                {
                    var item = debit.ItemId is { } id ? items.GetValueOrDefault(id) : null;
                    return debit with { Title = item?.Title, Barcode = item?.Barcode };
                }),
            ]);
    }

    public Task<ListedPage<AccountCredit>> ListCreditsAsync(
        PatronId patronId,
        ListPage page,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);
        ArgumentNullException.ThrowIfNull(page);
        return ReadAsync(
            "listPatronCredits",
            $"patrons/{patronId}/account/credits?{KohaPaging.Query(page)}&_order_by={CreditOrder}",
            (response, answer) => ReadPage(response, answer, ReadCredit),
            cancellationToken);
    }

    public async Task<AccountCharge?> ReadChargeAsync(
        PatronId patronId,
        ChargeId chargeId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);
        ArgumentNullException.ThrowIfNull(chargeId);

        using var request = Get($"patrons/{patronId}/account/debits/{chargeId}", embed: null);
        using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);

        // Rule 5: Koha's 404 not_found is a charge that the patron does not have.
        return status == 404 && KohaLoanJson.IsNotFound(answer)
            ? null
            : Read(
                "getPatronDebit",
                status,
                response,
                answer,
                (_, debitAnswer) => KohaAccountJson.Object(debitAnswer?.RootElement) is { } debit ? ReadDebit(debit) : null);
    }

    public Task<IReadOnlyList<AccountCharge>> ListOwedChargesAsync(
        PatronId patronId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);
        return ListAllDebitsAsync(patronId, OwedFilter, cancellationToken);
    }

    public Task<IReadOnlyList<AccountCharge>> ListUnreturnedFinesAsync(
        PatronId patronId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);
        return ListAllDebitsAsync(patronId, UnreturnedFineFilter, cancellationToken);
    }

    public Task PayAsync(PatronId patronId, decimal amount, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);
        return AddCreditAsync(
            patronId,
            chargeId: null,
            new JsonObject
            {
                ["credit_type"] = "PAYMENT",
                ["amount"] = amount,
                ["library_id"] = options.Value.LibraryId,
            },
            cancellationToken);
    }

    public Task PayChargesAsync(
        PatronId patronId,
        decimal amount,
        IReadOnlyList<int> chargeIds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);
        ArgumentNullException.ThrowIfNull(chargeIds);
        return AddCreditAsync(
            patronId,
            chargeId: null,
            new JsonObject
            {
                ["credit_type"] = "PAYMENT",
                ["amount"] = amount,
                ["account_lines_ids"] = new JsonArray([.. chargeIds.Select(id => (JsonNode)id)]),
                ["library_id"] = options.Value.LibraryId,
            },
            cancellationToken);
    }

    public Task WaiveAsync(
        PatronId patronId,
        ChargeId chargeId,
        decimal amount,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);
        ArgumentNullException.ThrowIfNull(chargeId);
        return AddCreditAsync(
            patronId,
            chargeId,
            new JsonObject
            {
                ["credit_type"] = "WRITEOFF",
                ["amount"] = amount,
                ["account_lines_ids"] = new JsonArray(chargeId.Value),
                ["library_id"] = options.Value.LibraryId,
            },
            cancellationToken);
    }

    /// <summary>Reads every debit of the patron that matches <paramref name="filter"/>, in one page of all lines.</summary>
    private async Task<IReadOnlyList<AccountCharge>> ListAllDebitsAsync(
        PatronId patronId,
        string filter,
        CancellationToken cancellationToken)
    {
        return await ReadAsync(
            "listPatronDebits",
            $"patrons/{patronId}/account/debits?q={Uri.EscapeDataString(filter)}&_per_page=-1",
            (_, answer) => ReadDebits(answer),
            cancellationToken);
    }

    /// <summary>Sends <c>addPatronCredit</c> one time. Koha answers 201 when it stored the credit.</summary>
    private async Task AddCreditAsync(
        PatronId patronId,
        ChargeId? chargeId,
        JsonObject body,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            new Uri(options.Value.ApiBaseAddress, $"patrons/{patronId}/account/credits"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");

        using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        if (status != 201)
        {
            throw KohaFailures.Status(
                logger,
                chargeId is null
                    ? $"addPatronCredit in fines for patron {patronId}"
                    : $"addPatronCredit in fines for patron {patronId}, charge {chargeId}",
                status);
        }
    }

    /// <summary>Sends one GET and reads Koha's answer with <paramref name="read"/>, as <see cref="Read"/> does.</summary>
    private async Task<T> ReadAsync<T>(
        string operation,
        string pathAndQuery,
        Func<HttpResponseMessage, JsonDocument?, T?> read,
        CancellationToken cancellationToken,
        string? embed = null)
        where T : class
    {
        using var request = Get(pathAndQuery, embed);
        using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        return Read(operation, status, response, answer, read);
    }

    private HttpRequestMessage Get(string pathAndQuery, string? embed)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, new Uri(options.Value.ApiBaseAddress, pathAndQuery));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (embed is not null)
        {
            request.Headers.Add(KohaLoanJson.EmbedHeader, embed);
        }

        return request;
    }

    /// <summary>
    /// Reads a 200 answer with <paramref name="read"/>. Another status, and an answer that <paramref name="read"/> turns
    /// into <c>null</c>, are a <see cref="KohaFailedException"/>.
    /// </summary>
    private T Read<T>(
        string operation,
        int status,
        HttpResponseMessage response,
        JsonDocument? answer,
        Func<HttpResponseMessage, JsonDocument?, T?> read)
        where T : class =>
        status == 200
            ? read(response, answer) ?? throw KohaFailures.InvalidAnswer(logger, $"{operation} in fines", status)
            : throw KohaFailures.Status(logger, $"{operation} in fines", status);

    /// <summary>
    /// The two totals, the balance, and the owed amount of each outstanding debit (brief 030, rule 2, and step 7);
    /// Koha writes the unapplied credit as a number of 0 or less. A line without a positive <c>account_line_id</c> or
    /// an <c>amount_outstanding</c> is an invalid response.
    /// </summary>
    private static PatronAccount? ReadAccount(JsonDocument? answer)
    {
        var account = KohaAccountJson.Object(answer?.RootElement);
        return account is not null
            && KohaAccountJson.Amount(account, "balance") is { } balance
            && account.TryGetValue("outstanding_debits", out var debits)
            && KohaAccountJson.Object(debits) is { } debitTotals
            && KohaAccountJson.Amount(debitTotals, "total") is { } owed
            && ReadOwedCharges(debitTotals) is { } owedCharges
            && account.TryGetValue("outstanding_credits", out var credits)
            && KohaAccountJson.Object(credits) is { } creditTotals
            && KohaAccountJson.Amount(creditTotals, "total") is { } credit
                ? new PatronAccount(owed, Math.Abs(credit), balance, owedCharges)
                : null;
    }

    /// <summary>
    /// Each outstanding debit with its owed amount, its status, and its loan (brief 030, step 7; brief 037, rule 2). Koha
    /// writes these lines with the names of <c>account_line</c>, as for a debit.
    /// </summary>
    private static List<OwedCharge>? ReadOwedCharges(IReadOnlyDictionary<string, JsonElement> debitTotals)
    {
        if (!debitTotals.TryGetValue("lines", out var lines) || lines.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var owedCharges = new List<OwedCharge>();
        foreach (var line in lines.EnumerateArray())
        {
            if (KohaAccountJson.Object(line) is not { } properties
                || KohaAccountJson.PositiveNumber(properties, "account_line_id") is not { } id
                || KohaAccountJson.Amount(properties, "amount_outstanding") is not { } owed)
            {
                return null;
            }

            owedCharges.Add(new OwedCharge(
                id,
                owed,
                ReadableJson.Text(properties, "status"),
                KohaAccountJson.PositiveNumber(properties, "checkout_id")));
        }

        return owedCharges;
    }

    /// <summary>A JSON array of debits; anything that cannot be read is an invalid response (<c>null</c>).</summary>
    private static List<AccountCharge>? ReadDebits(JsonDocument? answer)
    {
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } lines)
        {
            return null;
        }

        var debits = new List<AccountCharge>();
        foreach (var line in lines.EnumerateArray())
        {
            if (KohaAccountJson.Object(line) is not { } properties || ReadDebit(properties) is not { } debit)
            {
                return null;
            }

            debits.Add(debit);
        }

        return debits;
    }

    /// <summary>
    /// A JSON array of account lines, each read by <paramref name="readLine"/>, with Koha's count of all lines.
    /// Anything that cannot be read is an invalid response (<c>null</c>): no line is left out.
    /// </summary>
    private static ListedPage<TLine>? ReadPage<TLine>(
        HttpResponseMessage response,
        JsonDocument? answer,
        Func<IReadOnlyDictionary<string, JsonElement>, TLine?> readLine)
        where TLine : class
    {
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } lines || KohaPaging.TotalCount(response) is not { } total)
        {
            return null;
        }

        var entries = new List<TLine>();
        foreach (var line in lines.EnumerateArray())
        {
            if (KohaAccountJson.Object(line) is not { } properties || readLine(properties) is not { } entry)
            {
                return null;
            }

            entries.Add(entry);
        }

        return total >= entries.Count ? new ListedPage<TLine>(total, entries) : null;
    }

    private static AccountCharge? ReadDebit(IReadOnlyDictionary<string, JsonElement> debit) =>
        KohaAccountJson.PositiveNumber(debit, "account_line_id") is { } id
        && KohaLoanJson.DateTime(debit, "date") is { } date
        && KohaAccountJson.Amount(debit, "amount") is { } amount
        && KohaAccountJson.Amount(debit, "amount_outstanding") is { } owed
            ? new AccountCharge(
                id,
                date,
                ReadableJson.Text(debit, "type"),
                KohaAccountJson.PositiveNumber(debit, "item_id"),
                Title: null,
                Barcode: null,
                amount,
                owed,
                ReadableJson.Text(debit, "status"),
                KohaAccountJson.PositiveNumber(debit, "checkout_id"))
            : null;

    /// <summary>Koha writes a credit's amount as a negative number.</summary>
    private static AccountCredit? ReadCredit(IReadOnlyDictionary<string, JsonElement> credit) =>
        KohaAccountJson.PositiveNumber(credit, "account_line_id") is { } id
        && KohaLoanJson.DateTime(credit, "date") is { } date
        && KohaAccountJson.Amount(credit, "amount") is { } amount
            ? new AccountCredit(id, date, ReadableJson.Text(credit, "type"), Math.Abs(amount))
            : null;

    /// <summary>
    /// The items that Koha still holds, by number. An item that Koha no longer holds is absent, and its charge shows
    /// no book (step 8).
    /// </summary>
    private static Dictionary<int, KohaLoanItem>? ReadItems(JsonDocument? answer)
    {
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } list)
        {
            return null;
        }

        var items = new Dictionary<int, KohaLoanItem>();
        foreach (var element in list.EnumerateArray())
        {
            if (KohaLoanJson.ReadItem(element) is not { } item)
            {
                return null;
            }

            items[item.ItemId.Value] = item;
        }

        return items;
    }
}
