using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Koha.Returns.Adapters;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Minioasis.Koha.Reservations.Adapters;

/// <summary>
/// Reads every current hold of Koha with one <c>listHolds</c> request, with its title and its patron, for the list "To
/// fetch from the shelf" (brief 023, part 3, rule 10) and for the titles list (brief 010, part 3, rule 7), and
/// translates Koha's answer (ER-010).
/// </summary>
/// <remarks>
/// Koha's paging is turned off, unlike <c>EX-014</c>, because Koha cannot say in one request whether a title has a copy
/// on the shelf, and the backend pages the rows (decision 10). The request is built here, because
/// <c>contracts/holds.openapi.json</c> has no generated client. The path, the parameter, and the header come from
/// <c>listHolds</c> in <c>contracts/holds.openapi.json</c> (EX-001). No log line holds patron data.
/// </remarks>
internal sealed class KohaListReservationsToFetchAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaListReservationsToFetchAdapter> logger) : IListReservationsToFetchGateway
{
    private const string Operation = "listHolds of every title";

    /// <summary>
    /// <c>GET /holds?_per_page=-1</c> with <c>x-koha-embed: biblio,patron</c>. Each hold must be one that
    /// <see cref="KohaHoldJson.ReadHold"/> can read; anything else is an invalid response, so that no title is left out.
    /// The patron is the embedded <c>patron</c>, or <c>null</c> when Koha embeds none.
    /// </summary>
    public async Task<IReadOnlyList<ReservationWithPatron>> ListReservationsAsync(CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(options.Value.ApiBaseAddress, "holds?_per_page=-1"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add(KohaHoldJson.EmbedHeader, "biblio,patron");

        using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        if (status != 200)
        {
            throw KohaFailures.Status(logger, Operation, status);
        }

        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } holds)
        {
            throw KohaFailures.InvalidAnswer(logger, Operation, status);
        }

        var reservations = new List<ReservationWithPatron>();
        foreach (var hold in holds.EnumerateArray())
        {
            if (KohaHoldJson.ReadHold(hold) is not { } reservation)
            {
                throw KohaFailures.InvalidAnswer(logger, Operation, status);
            }

            reservations.Add(new ReservationWithPatron(reservation, KohaReturnJson.ReadPatron(hold, "patron")));
        }

        return reservations;
    }
}
