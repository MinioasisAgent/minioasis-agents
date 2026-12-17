using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Koha.Loans.Adapters;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Net.Http.Headers;

namespace Minioasis.Koha.Reservations.Adapters;

/// <summary>
/// Cancels a reservation in Koha with one <c>deleteHold</c> request, sent one time and never repeated (brief 023, part
/// 3, rule 7; EX-010), and translates Koha's answer (ER-010).
/// </summary>
/// <remarks>
/// The request is built here and not by the generated client, which would send a request body that Koha does not
/// need. The path and the method come from <c>deleteHold</c> in <c>contracts/holds.openapi.json</c> (EX-001).
/// </remarks>
internal sealed class KohaCancelReservationAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaCancelReservationAdapter> logger) : ICancelReservationGateway
{
    public async Task<bool> CancelReservationAsync(ReservationId reservationId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reservationId);

        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        using var request = new HttpRequestMessage(HttpMethod.Delete, new Uri(options.Value.ApiBaseAddress, $"holds/{reservationId}"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await client.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        if (status == 204)
        {
            return true;
        }

        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        return status == 404 && KohaLoanJson.IsNotFound(answer)
            ? false
            : throw KohaFailures.Status(logger, "deleteHold in reservations.cancel", status);
    }
}
