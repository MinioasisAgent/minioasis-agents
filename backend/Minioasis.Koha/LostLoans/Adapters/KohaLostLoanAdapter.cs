using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.LostLoans.Abstractions;
using Minioasis.Application.LostLoans.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.LostLoans.Adapters;

/// <summary>
/// The Koha requests of marking a loan lost (brief 039, part 3): <c>listHolds</c> and <c>listPatronDebits</c> read, and
/// <c>addPatronDebit</c>, <c>addCheckin</c>, and <c>updateBiblioItem</c> make writes A, B, and C. Each write is sent
/// one time and never repeated (rule 5; EX-010), and any answer other than its success status (201, 200, 200) is a
/// failure (ER-010).
/// </summary>
/// <remarks>
/// The requests are built here and not by the generated clients, so that each body holds exactly the properties that
/// the brief names. The paths, methods, parameters, and bodies come from <c>listHolds</c> in
/// <c>contracts/holds.openapi.json</c>, <c>listPatronDebits</c> and <c>addPatronDebit</c> in
/// <c>contracts/patrons.openapi.json</c>, <c>addCheckin</c> in <c>contracts/checkins.openapi.json</c>, and
/// <c>updateBiblioItem</c> in <c>contracts/biblios.openapi.json</c> (EX-001). The return sends no <c>exempt_fine</c>,
/// so that Koha keeps the late fine (decision 1). No log line holds patron data.
/// </remarks>
internal sealed class KohaLostLoanAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaLostLoanAdapter> logger) : ILostLoanGateway
{
    private const string Json = "application/json";

    /// <summary>
    /// <c>GET /holds?biblio_id={id}&amp;_match=exact</c> with Koha's paging turned off, as brief 023 reads a title's
    /// holds. Without <c>_match=exact</c>, Koha would also return the holds of every title whose number contains this
    /// one, such as 866 for 86 (test Koha, 26.11, 2026-12-26). Each hold needs a <c>status</c> that is a string or
    /// <c>null</c> and a boolean <c>suspended</c>; anything else is an invalid response, so that no hold is left out.
    /// </summary>
    public async Task<IReadOnlyList<TitleHold>> ListTitleHoldsAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        var operation = $"listHolds in lost.mark for title {titleId}";
        using var response = await SendAsync(HttpMethod.Get, $"holds?biblio_id={titleId}&_match=exact&_per_page=-1", body: null, cancellationToken);
        var status = (int)response.StatusCode;
        if (status != 200)
        {
            throw KohaFailures.Status(logger, operation, status);
        }

        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } list)
        {
            throw KohaFailures.InvalidAnswer(logger, operation, status);
        }

        var holds = new List<TitleHold>();
        foreach (var hold in list.EnumerateArray())
        {
            if (hold.ValueKind != JsonValueKind.Object
                || !hold.TryGetProperty("status", out var holdStatus)
                || holdStatus.ValueKind is not (JsonValueKind.Null or JsonValueKind.String)
                || !hold.TryGetProperty("suspended", out var suspended)
                || suspended.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                throw KohaFailures.InvalidAnswer(logger, operation, status);
            }

            holds.Add(new TitleHold(holdStatus.GetString(), suspended.GetBoolean()));
        }

        return holds;
    }

    /// <summary>
    /// <c>GET /patrons/{id}/account/debits</c> with a URL-encoded <c>q</c> of the debit type <c>LOST</c> and the loan's
    /// <c>checkout_id</c>, and Koha's paging turned off, as brief 037 filters this route. Each debit needs a positive
    /// <c>account_line_id</c>; anything else is an invalid response.
    /// </summary>
    public async Task<IReadOnlyList<int>> ListLostChargesAsync(
        PatronId patronId,
        LoanId loanId,
        CancellationToken cancellationToken)
    {
        var operation = $"listPatronDebits in lost.mark for patron {patronId}, loan {loanId}";
        var filter = new JsonObject { ["type"] = "LOST", ["checkout_id"] = loanId.Value }.ToJsonString();
        using var response = await SendAsync(
            HttpMethod.Get,
            $"patrons/{patronId}/account/debits?q={Uri.EscapeDataString(filter)}&_per_page=-1",
            body: null,
            cancellationToken);
        var status = (int)response.StatusCode;
        if (status != 200)
        {
            throw KohaFailures.Status(logger, operation, status);
        }

        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } list)
        {
            throw KohaFailures.InvalidAnswer(logger, operation, status);
        }

        var charges = new List<int>();
        foreach (var debit in list.EnumerateArray())
        {
            if (debit.ValueKind != JsonValueKind.Object
                || !debit.TryGetProperty("account_line_id", out var id)
                || id.ValueKind != JsonValueKind.Number
                || !id.TryGetInt32(out var number)
                || number <= 0)
            {
                throw KohaFailures.InvalidAnswer(logger, operation, status);
            }

            charges.Add(number);
        }

        return charges;
    }

    /// <summary>
    /// Write A: <c>POST /patrons/{id}/account/debits</c> with exactly <c>type</c> <c>LOST</c>, <c>amount</c>,
    /// <c>item_id</c>, <c>checkout_id</c>, and <c>library_id</c>. Koha answers 201 when it stored the debit.
    /// </summary>
    public async Task AddLostChargeAsync(
        PatronId patronId,
        LoanId loanId,
        ItemId itemId,
        decimal amount,
        CancellationToken cancellationToken)
    {
        var body = new JsonObject
        {
            ["type"] = "LOST",
            ["amount"] = amount,
            ["item_id"] = itemId.Value,
            ["checkout_id"] = loanId.Value,
            ["library_id"] = options.Value.LibraryId,
        };
        using var response = await SendAsync(HttpMethod.Post, $"patrons/{patronId}/account/debits", body, cancellationToken);
        ExpectStatus(response, 201, $"addPatronDebit in lost.mark for patron {patronId}, loan {loanId}");
    }

    /// <summary>
    /// Write B: <c>POST /checkins</c> with exactly <c>item_id</c> and <c>library_id</c>. Koha answers 200 when it ended
    /// the loan.
    /// </summary>
    public async Task ReturnCopyAsync(ItemId itemId, CancellationToken cancellationToken)
    {
        var body = new JsonObject
        {
            ["item_id"] = itemId.Value,
            ["library_id"] = options.Value.LibraryId,
        };
        using var response = await SendAsync(HttpMethod.Post, "checkins", body, cancellationToken);
        ExpectStatus(response, 200, $"addCheckin in lost.mark for copy {itemId}");
    }

    /// <summary>
    /// Write C: <c>PUT /biblios/{biblio_id}/items/{item_id}</c> with only <c>lost_status</c> 1, as brief 031 sends it.
    /// Koha answers 200 when it stored the status.
    /// </summary>
    public async Task MarkCopyLostAsync(TitleId titleId, ItemId itemId, CancellationToken cancellationToken)
    {
        var body = new JsonObject { ["lost_status"] = 1 };
        using var response = await SendAsync(HttpMethod.Put, $"biblios/{titleId}/items/{itemId}", body, cancellationToken);
        ExpectStatus(response, 200, $"updateBiblioItem in lost.mark for title {titleId}, copy {itemId}");
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string pathAndQuery,
        JsonObject? body,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, new Uri(options.Value.ApiBaseAddress, pathAndQuery));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(Json));
        if (body is not null)
        {
            request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, Json);
        }

        return await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
    }

    /// <summary>Any status of a write other than <paramref name="success"/> is a failure of brief 001 (rule 5).</summary>
    private void ExpectStatus(HttpResponseMessage response, int success, string operation)
    {
        var status = (int)response.StatusCode;
        if (status != success)
        {
            throw KohaFailures.Status(logger, operation, status);
        }
    }
}
