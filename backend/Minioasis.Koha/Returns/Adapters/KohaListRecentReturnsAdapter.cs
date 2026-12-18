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
/// Reads one page of the recent returns from Koha with one <c>listCheckouts</c> request of the returned loans, newest
/// return first, with Koha's count of all returned loans, and translates Koha's answer (brief 008,
/// part 3, rule 6; brief 016, part 3, rules 6 and 7; ER-010).
/// </summary>
/// <remarks>
/// The request is built here and not by the generated client, because the generated method cannot send
/// <c>x-koha-embed</c>, and the generated <c>Checkout</c> type converts Koha's date-times to the server's time zone,
/// against rule 7. The path, the parameters, and the header come from <c>listCheckouts</c> in
/// <c>contracts/checkouts.openapi.json</c> (EX-001).
/// </remarks>
internal sealed class KohaListRecentReturnsAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaListRecentReturnsAdapter> logger) : IListRecentReturnsGateway
{
    private const string Operation = "listCheckouts in returns.list";

    public async Task<ListedPage<ReturnedLoan>> ListRecentReturnsAsync(ListPage page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);

        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(options.Value.ApiBaseAddress, $"checkouts?checked_in=true&_order_by=-checkin_date&{KohaPaging.Query(page)}"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add(KohaLoanJson.EmbedHeader, "item.biblio,patron");

        using var response = await client.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        if (status != 200)
        {
            throw KohaFailures.Status(logger, Operation, status);
        }

        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        return ReadLoans(answer) is { } loans && KohaPaging.TotalCount(response) is { } total && total >= loans.Count
            ? new ListedPage<ReturnedLoan>(total, loans)
            : throw KohaFailures.InvalidAnswer(logger, Operation, status);
    }

    /// <summary>
    /// A JSON array of checkouts, each an object with a <c>checkin_date</c> and a <c>due_date</c> in Koha's format, in
    /// Koha's order. An item that Koha no longer holds is embedded as <c>null</c>, and so is a deleted patron (test
    /// Koha, 26.11, 2026-12-04): the loan is kept, without the book or the patron (rule 6). Anything else is an invalid
    /// response (<c>null</c>).
    /// </summary>
    private static List<ReturnedLoan>? ReadLoans(JsonDocument? answer)
    {
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } checkouts)
        {
            return null;
        }

        var loans = new List<ReturnedLoan>();
        foreach (var checkout in checkouts.EnumerateArray())
        {
            if (checkout.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var properties = ReadableJson.Properties(checkout);
            if (KohaLoanJson.DateTime(properties, "checkin_date") is not { } returnedAt
                || KohaLoanJson.DateTime(properties, "due_date") is not { } dueAt)
            {
                return null;
            }

            var item = properties.TryGetValue("item", out var embedded) ? KohaLoanJson.ReadItem(embedded) : null;
            loans.Add(new ReturnedLoan(
                item?.BibliographicRecordId,
                item?.Barcode,
                item?.Title,
                returnedAt,
                dueAt,
                KohaReturnJson.ReadPatron(properties, "patron")));
        }

        return loans;
    }
}
