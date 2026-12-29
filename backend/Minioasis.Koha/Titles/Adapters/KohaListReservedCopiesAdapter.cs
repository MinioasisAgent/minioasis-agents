using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Koha.Reservations.Adapters;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Net.Http.Headers;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// Reads the copies that Koha's current holds name with one <c>listHolds</c> request, for the titles list (brief 010,
/// part 3, rule 7), and translates Koha's answer (ER-010).
/// </summary>
/// <remarks>
/// The request embeds neither the title nor the patron of a hold, because the count needs only <c>item_id</c>, and Koha
/// answers faster without them. Koha's paging is turned off, unlike <c>EX-014</c>, because the count needs every hold and
/// no list of them is returned. The request is built here, because <c>contracts/holds.openapi.json</c> has no generated
/// client. The path and the parameter come from <c>listHolds</c> in that contract (EX-001). No log line holds patron data.
/// </remarks>
internal sealed class KohaListReservedCopiesAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaListReservedCopiesAdapter> logger) : IListReservedCopiesGateway
{
    private const string Operation = "listHolds in titles";

    /// <summary>
    /// <c>GET /holds?_per_page=-1</c>. Each hold must be one that <see cref="KohaHoldJson.ReadHold"/> can read; anything
    /// else is an invalid response, so that no copy is counted wrongly.
    /// </summary>
    public async Task<IReadOnlySet<int>> ListReservedCopiesAsync(CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(options.Value.ApiBaseAddress, "holds?_per_page=-1"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        if (status != 200)
        {
            throw KohaFailures.Status(logger, Operation, status);
        }

        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        var holds = KohaHoldJson.ReadHolds(answer) ?? throw KohaFailures.InvalidAnswer(logger, Operation, status);
        return holds.Select(hold => hold.ItemId).OfType<int>().ToHashSet();
    }
}
