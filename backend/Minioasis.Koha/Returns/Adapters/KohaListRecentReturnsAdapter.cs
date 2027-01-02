using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Returns.Abstractions;
using Minioasis.Application.Returns.Models;
using Minioasis.Application.Shared.Models;
using Minioasis.Koha.Loans.Adapters;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Minioasis.Koha.Returns.Adapters;

/// <summary>
/// Reads one page of the recent returns from Koha with one <c>listCheckouts</c> request of the ended loans that have a
/// return time, newest return first, with Koha's count of all of them, and translates Koha's answer (brief 008, part 3,
/// rule 6; brief 016, part 3, rules 6 and 7; ER-010).
/// </summary>
/// <remarks>
/// The request is built here and not by a generated client, because a generated method could not send
/// <c>x-koha-embed</c>, and a generated <c>Checkout</c> type would convert Koha's date-times to the server's time zone,
/// against rule 7. The path, the parameters, and the header come from <c>listCheckouts</c> in
/// <c>contracts/checkouts.openapi.json</c> (EX-001).
/// </remarks>
internal sealed class KohaListRecentReturnsAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaListRecentReturnsAdapter> logger) : IListRecentReturnsGateway
{
    private const string Operation = "listCheckouts in returns.list";

    /// <summary>
    /// Koha's filter of the ended loans that have a return time. It leaves out, from the list and from Koha's count, the
    /// migrated loans that the old system closed because the book was reported lost (brief 016, part 3, rule 6).
    /// </summary>
    private const string ReturnedFilter = """{"checkin_date":{"!=":null}}""";

    public async Task<ListedPage<ReturnedLoan>> ListRecentReturnsAsync(ListPage page, CancellationToken cancellationToken)
    {
        // The checkout's number breaks a tie of return times, so that each page continues the previous one (EX-014).
        // Koha reads two sort keys only as one comma list, as the contract describes; a repeated _order_by was ignored
        // after its first key (test Koha, 26.11, 2026-12-28).
        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(
                options.Value.ApiBaseAddress,
                $"checkouts?checked_in=true&q={Uri.EscapeDataString(ReturnedFilter)}&_order_by=-checkin_date,-checkout_id&{KohaPaging.Query(page)}"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add(KohaLoanJson.EmbedHeader, "item.biblio,patron");

        using var response = await client.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        if (status != 200)
        {
            throw KohaFailures.Status(logger, Operation, status);
        }

        // Each checkout needs a checkin_date and a due_date in Koha's format; anything else is an invalid response. That
        // includes a null checkin_date, because the filter must have left that loan out. An item that Koha no longer
        // holds is embedded as null, and so is a deleted patron (test Koha, 26.11, 2026-12-04): the loan is kept, without
        // the book or the patron (rule 6).
        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } checkouts)
        {
            throw KohaFailures.InvalidAnswer(logger, Operation, status);
        }

        var loans = new List<ReturnedLoan>();
        foreach (var checkout in checkouts.EnumerateArray())
        {
            if (checkout.ValueKind != JsonValueKind.Object
                || KohaLoanJson.DateTime(checkout, "checkin_date") is not { } returnedAt
                || KohaLoanJson.DateTime(checkout, "due_date") is not { } dueAt)
            {
                throw KohaFailures.InvalidAnswer(logger, Operation, status);
            }

            var item = checkout.TryGetProperty("item", out var embedded) ? KohaLoanJson.ReadItem(embedded) : null;
            loans.Add(new ReturnedLoan(
                item?.BibliographicRecordId,
                item?.Barcode,
                item?.Title,
                returnedAt,
                dueAt,
                KohaReturnJson.ReadPatron(checkout, "patron")));
        }

        return KohaPaging.TotalCount(response) is { } total && total >= loans.Count
            ? new ListedPage<ReturnedLoan>(total, loans)
            : throw KohaFailures.InvalidAnswer(logger, Operation, status);
    }
}
