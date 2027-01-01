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
/// Reads a patron's account from Koha and records charges, payments, waivers, deposit entries, and corrections in it
/// (briefs 022, 029, 060, and 061, part 3), and translates Koha's answers (ER-010).
/// </summary>
/// <remarks>
/// The requests are built here and not by the generated client, so that each body has exactly the properties of the
/// briefs, the date-times keep Koha's offset from UTC, and the list answers can be read with Koha's
/// <c>X-Total-Count</c> header. A read of every owed charge, every unreturned fine, or every deposit entry filters with
/// <c>q</c> and asks for one page of all lines (<c>_per_page=-1</c>). The filter key of the debit type is <c>type</c>,
/// because Koha answers 500 to <c>debit_type</c> (test Koha, 26.11, 2026-12-15); a list of types matches each of them
/// (test Koha, 26.11, 2026-12-31). The paths, parameters, and bodies come from <c>getPatronAccount</c>,
/// <c>listPatronDebits</c>, <c>getPatronDebit</c>, <c>addPatronDebit</c>, <c>listPatronCredits</c>, and
/// <c>addPatronCredit</c> in <c>contracts/patrons.openapi.json</c>, from <c>getPatronCredit</c> in
/// <c>contracts/official_koha_openapi.json</c>, from <c>listItems</c> in
/// <c>contracts/items.openapi.json</c>, and from <c>listCheckouts</c> in <c>contracts/checkouts.openapi.json</c>
/// (EX-001). A write is sent one time and never repeated (EX-010).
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

    /// <summary>Koha's filter of the overdue fines whose book has not been returned (brief 051, rule 4).</summary>
    private const string UnreturnedFineFilter = """{"type":"OVERDUE","status":"UNRETURNED"}""";

    /// <summary>Koha's filter of the deposit charges and of the correcting charges (brief 060, rules 1 and 6; brief 061, rule 2).</summary>
    private const string LedgerChargeFilter =
        $$"""{"type":["{{DebitTypes.Deposit}}","{{DebitTypes.DepositOut}}","{{DebitTypes.Donation}}","{{DebitTypes.DepositKept}}","{{DebitTypes.PaymentReversed}}","{{DebitTypes.WaiverReversed}}"]}""";

    /// <summary>
    /// Koha's filter of the credits that took money from the deposit and of the correcting credits (brief 060, rule 1;
    /// brief 061, rule 2).
    /// </summary>
    private const string LedgerCreditFilter =
        $$"""{"type":["{{CreditTypes.FromDeposit}}","{{CreditTypes.HandBackReversed}}","{{CreditTypes.DonationReversed}}","{{CreditTypes.KeptReversed}}"]}""";

    /// <summary>
    /// The two totals, the balance, and the owed amount of each outstanding debit (brief 030, rule 2, and step 7);
    /// Koha writes the unapplied credit as a number of 0 or less. The outstanding debits carry the fields of
    /// <c>account_line</c>, whose name of the debit type is <c>debit_type</c>, and each needs a positive
    /// <c>account_line_id</c> and an <c>amount_outstanding</c> (brief 037, rule 2).
    /// </summary>
    public Task<PatronAccount> ReadAccountAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        return ReadAsync(
            "getPatronAccount",
            $"patrons/{patronId}/account",
            (_, answer) =>
            {
                if (answer?.RootElement is not { ValueKind: JsonValueKind.Object } account
                    || Amount(account, "balance") is not { } balance
                    || !account.TryGetProperty("outstanding_debits", out var debits)
                    || debits.ValueKind != JsonValueKind.Object
                    || Amount(debits, "total") is not { } owed
                    || !debits.TryGetProperty("lines", out var lines)
                    || lines.ValueKind != JsonValueKind.Array
                    || !account.TryGetProperty("outstanding_credits", out var credits)
                    || credits.ValueKind != JsonValueKind.Object
                    || Amount(credits, "total") is not { } credit)
                {
                    return null;
                }

                var owedCharges = new List<OwedCharge>();
                foreach (var line in lines.EnumerateArray())
                {
                    if (line.ValueKind != JsonValueKind.Object
                        || PositiveNumber(line, "account_line_id") is not { } id
                        || Amount(line, "amount_outstanding") is not { } owedOnLine)
                    {
                        return null;
                    }

                    owedCharges.Add(new OwedCharge(
                        id,
                        Text(line, "debit_type"),
                        owedOnLine,
                        Text(line, "status"),
                        PositiveNumber(line, "checkout_id")));
                }

                return new PatronAccount(owed, Math.Abs(credit), balance, owedCharges);
            },
            cancellationToken);
    }

    public async Task<ListedPage<AccountCharge>> ListChargesAsync(
        PatronId patronId,
        ListPage page,
        CancellationToken cancellationToken)
    {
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
                (_, answer) =>
                {
                    // An item that Koha no longer holds is absent, and its charge shows no book (step 8).
                    if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } list)
                    {
                        return null;
                    }

                    var found = new Dictionary<int, KohaLoanItem>();
                    foreach (var element in list.EnumerateArray())
                    {
                        if (KohaLoanJson.ReadItem(element) is not { } item)
                        {
                            return null;
                        }

                        found[item.ItemId.Value] = item;
                    }

                    return found;
                },
                cancellationToken,
                embed: "biblio");
        }

        List<(int ItemId, ChargeLoan Dates)> loans = itemIds.Count > 0
            ?
            [
                .. await ReadLoansAsync(patronId, itemIds, returned: false, cancellationToken),
                .. await ReadLoansAsync(patronId, itemIds, returned: true, cancellationToken),
            ]
            : [];

        return new ListedPage<AccountCharge>(
            debits.Total,
            [
                .. debits.Entries.Select(debit =>
                {
                    var item = debit.ItemId is { } id ? items.GetValueOrDefault(id) : null;
                    // Brief 052, rule 1: the title's number goes with its name, so a charge without a title links nowhere.
                    return debit with
                    {
                        TitleId = item?.Title is null ? null : item.BibliographicRecordId,
                        Title = item?.Title,
                        Barcode = item?.Barcode,
                        Loan = LoanOf(debit, loans),
                    };
                }),
            ]);
    }

    public Task<ListedPage<AccountCredit>> ListCreditsAsync(
        PatronId patronId,
        ListPage page,
        CancellationToken cancellationToken)
    {
        return ReadAsync(
            "listPatronCredits",
            $"patrons/{patronId}/account/credits?{KohaPaging.Query(page)}&_order_by={CreditOrder}",
            (response, answer) => ReadPage(response, answer, ReadCredit),
            cancellationToken);
    }

    public Task<AccountCharge?> ReadChargeAsync(PatronId patronId, ChargeId chargeId, CancellationToken cancellationToken) =>
        ReadLineAsync("getPatronDebit", $"patrons/{patronId}/account/debits/{chargeId}", ReadDebit, cancellationToken);

    /// <summary>
    /// Koha answers 404 for a credit of another patron and for a debit, as for an unknown number (test Koha, 26.11,
    /// 2027-01-01).
    /// </summary>
    public Task<AccountCredit?> ReadCreditAsync(PatronId patronId, ChargeId creditId, CancellationToken cancellationToken) =>
        ReadLineAsync("getPatronCredit", $"patrons/{patronId}/account/credits/{creditId}", ReadCredit, cancellationToken);

    public Task<IReadOnlyList<AccountCharge>> ListOwedChargesAsync(
        PatronId patronId,
        CancellationToken cancellationToken)
    {
        return ListAllDebitsAsync(patronId, OwedFilter, cancellationToken);
    }

    public Task<IReadOnlyList<AccountCharge>> ListUnreturnedFinesAsync(
        PatronId patronId,
        CancellationToken cancellationToken)
    {
        return ListAllDebitsAsync(patronId, UnreturnedFineFilter, cancellationToken);
    }

    public Task<IReadOnlyList<AccountCharge>> ListLedgerChargesAsync(
        PatronId patronId,
        CancellationToken cancellationToken)
    {
        return ListAllDebitsAsync(patronId, LedgerChargeFilter, cancellationToken);
    }

    public async Task<IReadOnlyList<AccountCredit>> ListLedgerCreditsAsync(
        PatronId patronId,
        CancellationToken cancellationToken)
    {
        return await ReadAsync(
            "listPatronCredits",
            $"patrons/{patronId}/account/credits?q={Uri.EscapeDataString(LedgerCreditFilter)}&_per_page=-1",
            (_, answer) => ReadLines(answer, ReadCredit),
            cancellationToken);
    }

    public async Task<int> AddChargeAsync(
        PatronId patronId,
        string debitType,
        decimal amount,
        string? note,
        CancellationToken cancellationToken)
    {
        var body = new JsonObject
        {
            ["type"] = debitType,
            ["amount"] = amount,
            ["library_id"] = options.Value.LibraryId,
        };
        if (note is not null)
        {
            body["internal_note"] = note;
        }

        var operation = $"addPatronDebit {debitType} in fines for patron {patronId}";
        using var request = Post($"patrons/{patronId}/account/debits", body);
        using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        if (status != 201)
        {
            throw KohaFailures.Status(logger, operation, status);
        }

        // Without its number, no credit could be set against the charge.
        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        return answer?.RootElement is { ValueKind: JsonValueKind.Object } debit && PositiveNumber(debit, "account_line_id") is { } id
            ? id
            : throw KohaFailures.InvalidAnswer(logger, operation, status);
    }

    public Task TakeFromDepositAsync(
        PatronId patronId,
        decimal amount,
        IReadOnlyList<int> chargeIds,
        CancellationToken cancellationToken)
    {
        return AddCreditAsync(patronId, chargeId: null, NamedCredit(CreditTypes.FromDeposit, amount, chargeIds), cancellationToken);
    }

    public Task PayChargesAsync(
        PatronId patronId,
        decimal amount,
        IReadOnlyList<int> chargeIds,
        CancellationToken cancellationToken)
    {
        return AddCreditAsync(
            patronId,
            chargeId: null,
            NamedCredit(CreditTypes.Payment, amount, chargeIds),
            cancellationToken);
    }

    public Task WaiveAsync(
        PatronId patronId,
        ChargeId chargeId,
        decimal amount,
        string reason,
        CancellationToken cancellationToken)
    {
        return AddCreditAsync(
            patronId,
            chargeId,
            NotedCredit(CreditTypes.Waiver, amount, chargeId.Value, reason),
            cancellationToken);
    }

    public Task CreditChargeAsync(
        PatronId patronId,
        string creditType,
        decimal amount,
        int chargeId,
        string note,
        CancellationToken cancellationToken)
    {
        return AddCreditAsync(patronId, chargeId: null, NotedCredit(creditType, amount, chargeId, note), cancellationToken);
    }

    /// <summary>
    /// Rule 9: the patron's loan of the charge's item whose checkout is the latest one not after the charge, or
    /// <c>null</c>. The charge's <c>checkout_id</c> is not used, because Koha empties it at the check-in (test Koha,
    /// 26.11, 2026-12-28).
    /// </summary>
    private static ChargeLoan? LoanOf(AccountCharge charge, IReadOnlyList<(int ItemId, ChargeLoan Dates)> loans) =>
        charge.ItemId is { } itemId
            ? loans
                .Where(loan => loan.ItemId == itemId && loan.Dates.CheckoutDate <= charge.Date)
                .Select(loan => loan.Dates)
                .MaxBy(dates => dates.CheckoutDate)
            : null;

    /// <summary>
    /// Reads every loan of the patron of the <paramref name="itemIds"/> in one page of all loans: those still out, or
    /// with <c>checked_in</c> those returned (rule 9). Without <c>checked_in</c> Koha answers only the loans still out
    /// (test Koha, 26.11, 2026-12-28). A loan needs a positive <c>item_id</c>, a <c>checkout_date</c>, a
    /// <c>due_date</c>, and, when it is returned, a <c>checkin_date</c>.
    /// </summary>
    private Task<List<(int ItemId, ChargeLoan Dates)>> ReadLoansAsync(
        PatronId patronId,
        IReadOnlyList<int> itemIds,
        bool returned,
        CancellationToken cancellationToken)
    {
        var filter = new JsonObject
        {
            ["patron_id"] = patronId.Value,
            ["item_id"] = new JsonArray([.. itemIds.Select(id => (JsonNode)id)]),
        };
        return ReadAsync(
            "listCheckouts",
            $"checkouts?q={Uri.EscapeDataString(filter.ToJsonString())}&_per_page=-1{(returned ? "&checked_in=true" : string.Empty)}",
            (_, answer) =>
            {
                if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } checkouts)
                {
                    return null;
                }

                var loans = new List<(int ItemId, ChargeLoan Dates)>();
                foreach (var checkout in checkouts.EnumerateArray())
                {
                    if (checkout.ValueKind != JsonValueKind.Object
                        || PositiveNumber(checkout, "item_id") is not { } itemId
                        || KohaLoanJson.DateTime(checkout, "checkout_date") is not { } checkedOutAt
                        || KohaLoanJson.DateTime(checkout, "due_date") is not { } dueAt)
                    {
                        return null;
                    }

                    var checkedInAt = KohaLoanJson.DateTime(checkout, "checkin_date");
                    if (returned && checkedInAt is null)
                    {
                        return null;
                    }

                    loans.Add((itemId, new ChargeLoan(checkedOutAt, dueAt, returned ? checkedInAt : null)));
                }

                return loans;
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
            (_, answer) => ReadLines(answer, ReadDebit),
            cancellationToken);
    }

    /// <summary>The body of a credit that Koha sets against exactly the charges <paramref name="chargeIds"/>.</summary>
    private JsonObject NamedCredit(string creditType, decimal amount, IReadOnlyList<int> chargeIds) => new()
    {
        ["credit_type"] = creditType,
        ["amount"] = amount,
        ["account_lines_ids"] = new JsonArray([.. chargeIds.Select(id => (JsonNode)id)]),
        ["library_id"] = options.Value.LibraryId,
    };

    /// <summary>The body of a credit that Koha sets against the one charge, with a note.</summary>
    private JsonObject NotedCredit(string creditType, decimal amount, int chargeId, string note)
    {
        var body = NamedCredit(creditType, amount, [chargeId]);
        body["note"] = note;
        return body;
    }

    private HttpRequestMessage Post(string path, JsonObject body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, new Uri(options.Value.ApiBaseAddress, path));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        return request;
    }

    /// <summary>Sends <c>addPatronCredit</c> one time. Koha answers 201 when it stored the credit.</summary>
    private async Task AddCreditAsync(
        PatronId patronId,
        ChargeId? chargeId,
        JsonObject body,
        CancellationToken cancellationToken)
    {
        using var request = Post($"patrons/{patronId}/account/credits", body);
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

    /// <summary>
    /// Reads one account line of the patron with <paramref name="readLine"/>, or returns <c>null</c> when Koha answers 404
    /// <c>not_found</c>, which means that the patron does not have it (brief 022, rule 5).
    /// </summary>
    private async Task<TLine?> ReadLineAsync<TLine>(
        string operation,
        string path,
        Func<JsonElement, TLine?> readLine,
        CancellationToken cancellationToken)
        where TLine : class
    {
        using var request = Get(path, embed: null);
        using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        return status == 404 && KohaLoanJson.IsNotFound(answer)
            ? null
            : Read(
                operation,
                status,
                response,
                answer,
                (_, line) => line?.RootElement is { ValueKind: JsonValueKind.Object } found ? readLine(found) : null);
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
    /// A JSON array of account lines, each read by <paramref name="readLine"/>, with Koha's count of all lines.
    /// Anything that cannot be read is an invalid response (<c>null</c>): no line is left out.
    /// </summary>
    private static ListedPage<TLine>? ReadPage<TLine>(
        HttpResponseMessage response,
        JsonDocument? answer,
        Func<JsonElement, TLine?> readLine)
        where TLine : class
    {
        return KohaPaging.TotalCount(response) is { } total && ReadLines(answer, readLine) is { } entries && total >= entries.Count
            ? new ListedPage<TLine>(total, entries)
            : null;
    }

    /// <summary>
    /// A JSON array of account lines, each read by <paramref name="readLine"/>, or <c>null</c> when one cannot be read:
    /// no line is left out.
    /// </summary>
    private static List<TLine>? ReadLines<TLine>(JsonDocument? answer, Func<JsonElement, TLine?> readLine)
        where TLine : class
    {
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } lines)
        {
            return null;
        }

        var entries = new List<TLine>();
        foreach (var line in lines.EnumerateArray())
        {
            if (line.ValueKind != JsonValueKind.Object || readLine(line) is not { } entry)
            {
                return null;
            }

            entries.Add(entry);
        }

        return entries;
    }

    private static AccountCharge? ReadDebit(JsonElement debit) =>
        PositiveNumber(debit, "account_line_id") is { } id
        && KohaLoanJson.DateTime(debit, "date") is { } date
        && Amount(debit, "amount") is { } amount
        && Amount(debit, "amount_outstanding") is { } owed
            ? new AccountCharge(
                id,
                date,
                Text(debit, "type"),
                PositiveNumber(debit, "item_id"),
                TitleId: null,
                Title: null,
                Barcode: null,
                amount,
                owed,
                Text(debit, "status"),
                PositiveNumber(debit, "checkout_id"),
                Note: Text(debit, "internal_note"))
            : null;

    /// <summary>Koha writes a credit's amount as a negative number.</summary>
    private static AccountCredit? ReadCredit(JsonElement credit) =>
        PositiveNumber(credit, "account_line_id") is { } id
        && KohaLoanJson.DateTime(credit, "date") is { } date
        && Amount(credit, "amount") is { } amount
            ? new AccountCredit(id, date, Text(credit, "type"), Math.Abs(amount), Text(credit, "internal_note"))
            : null;

    /// <summary>The named JSON number as a decimal, or <c>null</c> when it is missing, not a number, or too large.</summary>
    private static decimal? Amount(JsonElement properties, string name) =>
        properties.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var amount)
            ? amount
            : null;

    /// <summary>The named positive whole number, or <c>null</c> when it is missing, <c>null</c>, or anything else.</summary>
    private static int? PositiveNumber(JsonElement properties, string name) =>
        properties.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt32(out var number)
        && number > 0
            ? number
            : null;

    private static string? Text(JsonElement json, string name) =>
        json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
