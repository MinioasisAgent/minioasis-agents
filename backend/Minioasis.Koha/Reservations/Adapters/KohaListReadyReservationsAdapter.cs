using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Shared.Models;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Minioasis.Koha.Reservations.Adapters;

/// <summary>
/// Reads one page of the books ready for pickup from Koha with one <c>listHolds</c> request of the holds with status
/// <c>W</c>, earliest last day first, with Koha's count of all of them, and translates Koha's answer
/// (brief 023, part 2, step 7; part 3; EX-014; ER-010).
/// </summary>
/// <remarks>
/// The request is built here and not by a generated client, because a generated method could not send
/// <c>x-koha-embed</c> and would not return the header <c>X-Total-Count</c>. The path, the parameters, and the header
/// come from <c>listHolds</c> in <c>contracts/holds.openapi.json</c> (EX-001). No log line holds patron data.
/// </remarks>
internal sealed class KohaListReadyReservationsAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaListReadyReservationsAdapter> logger) : IListReadyReservationsGateway
{
    private const string Operation = "listHolds in reservations.list_ready";

    public async Task<ListedPage<ReadyReservation>> ListReadyReservationsAsync(ListPage page, CancellationToken cancellationToken)
    {
        // The hold's number breaks a tie of last days, so that each page continues the previous one (EX-014). Koha reads
        // two sort keys only as one comma list (test Koha, 26.11, 2026-12-28).
        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(options.Value.ApiBaseAddress, $"holds?status=W&_order_by=%2Bexpiration_date,%2Bhold_id&{KohaPaging.Query(page)}"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add(KohaHoldJson.EmbedHeader, "biblio,item,patron");

        using var response = await client.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        if (status != 200)
        {
            throw KohaFailures.Status(logger, Operation, status);
        }

        // Each hold needs a positive hold_id; anything else is an invalid response, so that no book is left out. The
        // title, the copy, and the patron come from what Koha embeds; Koha embeds null for a record that it no longer
        // holds, and that part is then null.
        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } holds)
        {
            throw KohaFailures.InvalidAnswer(logger, Operation, status);
        }

        var reservations = new List<ReadyReservation>();
        foreach (var hold in holds.EnumerateArray())
        {
            if (hold.ValueKind != JsonValueKind.Object || KohaHoldJson.ReadId(hold) is not { } id)
            {
                throw KohaFailures.InvalidAnswer(logger, Operation, status);
            }

            var patron = KohaHoldJson.Embedded(hold, "patron") is { } embedded
                && KohaHoldJson.PositiveNumber(embedded, "patron_id") is { } number
                && PatronId.TryCreate(number, out var patronId)
                    ? new ReadyPatron(
                        patronId,
                        KohaHoldJson.TextOrNull(embedded, "cardnumber"),
                        KohaHoldJson.TextOrNull(embedded, "firstname"),
                        KohaHoldJson.TextOrNull(embedded, "surname"),
                        KohaHoldJson.TextOrNull(embedded, "phone"))
                    : null;
            reservations.Add(new ReadyReservation(
                id,
                KohaHoldJson.PositiveNumber(hold, "biblio_id"),
                KohaHoldJson.Embedded(hold, "biblio") is { } biblio ? KohaHoldJson.TextOrNull(biblio, "title") : null,
                KohaHoldJson.Embedded(hold, "item") is { } item ? KohaHoldJson.TextOrNull(item, "external_id") : null,
                patron,
                KohaHoldJson.Date(hold, "waiting_date"),
                KohaHoldJson.Date(hold, "expiration_date")));
        }

        return KohaPaging.TotalCount(response) is { } total && total >= reservations.Count
            ? new ListedPage<ReadyReservation>(total, reservations)
            : throw KohaFailures.InvalidAnswer(logger, Operation, status);
    }
}
