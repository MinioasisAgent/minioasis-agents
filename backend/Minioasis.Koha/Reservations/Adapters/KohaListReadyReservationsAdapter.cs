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
/// The request is built here and not by the generated client, because the generated method cannot send
/// <c>x-koha-embed</c> and does not return the header <c>X-Total-Count</c>. The path, the parameters, and the header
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
        ArgumentNullException.ThrowIfNull(page);

        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(options.Value.ApiBaseAddress, $"holds?status=W&_order_by=%2Bexpiration_date&{KohaPaging.Query(page)}"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add(KohaHoldJson.EmbedHeader, "biblio,item,patron");

        using var response = await client.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        if (status != 200)
        {
            throw KohaFailures.Status(logger, Operation, status);
        }

        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        return ReadReservations(answer) is { } reservations
            && KohaPaging.TotalCount(response) is { } total
            && total >= reservations.Count
                ? new ListedPage<ReadyReservation>(total, reservations)
                : throw KohaFailures.InvalidAnswer(logger, Operation, status);
    }

    /// <summary>
    /// A JSON array of holds, each with a positive <c>hold_id</c>. The title, the copy, and the patron come from what
    /// Koha embeds; Koha embeds <c>null</c> for a record that it no longer holds, and that part is then <c>null</c>.
    /// Anything else is an invalid response (<c>null</c>): no book is left out.
    /// </summary>
    private static List<ReadyReservation>? ReadReservations(JsonDocument? answer)
    {
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } holds)
        {
            return null;
        }

        var reservations = new List<ReadyReservation>();
        foreach (var hold in holds.EnumerateArray())
        {
            if (hold.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var properties = ReadableJson.Properties(hold);
            if (KohaHoldJson.ReadId(properties) is not { } id)
            {
                return null;
            }

            reservations.Add(new ReadyReservation(
                id,
                KohaHoldJson.PositiveNumber(properties, "biblio_id"),
                KohaHoldJson.Embedded(properties, "biblio") is { } biblio ? KohaHoldJson.TextOrNull(biblio, "title") : null,
                KohaHoldJson.Embedded(properties, "item") is { } item ? KohaHoldJson.TextOrNull(item, "external_id") : null,
                ReadPatron(KohaHoldJson.Embedded(properties, "patron")),
                KohaHoldJson.Date(properties, "waiting_date"),
                KohaHoldJson.Date(properties, "expiration_date")));
        }

        return reservations;
    }

    /// <summary>A patron with a positive <c>patron_id</c>, or <c>null</c>.</summary>
    private static ReadyPatron? ReadPatron(IReadOnlyDictionary<string, JsonElement>? patron) =>
        patron is not null
        && KohaHoldJson.PositiveNumber(patron, "patron_id") is { } number
        && PatronId.TryCreate(number, out var patronId)
            ? new ReadyPatron(
                patronId,
                KohaHoldJson.TextOrNull(patron, "cardnumber"),
                KohaHoldJson.TextOrNull(patron, "firstname"),
                KohaHoldJson.TextOrNull(patron, "surname"),
                KohaHoldJson.TextOrNull(patron, "phone"))
            : null;
}
