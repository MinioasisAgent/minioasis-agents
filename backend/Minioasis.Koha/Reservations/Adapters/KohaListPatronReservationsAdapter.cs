using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Koha.Loans.Adapters;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Minioasis.Koha.Reservations.Adapters;

/// <summary>
/// Reads a patron's current reservations from Koha with one <c>getPatronHolds</c> request, with the title and the copy
/// embedded, and translates Koha's answer (brief 023, part 3; ER-010).
/// </summary>
/// <remarks>
/// The request is built here and not by the generated client, because the generated method cannot send
/// <c>x-koha-embed</c>. The path, the parameter, and the header come from <c>getPatronHolds</c> in
/// <c>contracts/holds.openapi.json</c> (EX-001). <c>_per_page=-1</c> turns off Koha's paging: the patron type's
/// reservation limit bounds the list (EX-014).
/// </remarks>
internal sealed class KohaListPatronReservationsAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaListPatronReservationsAdapter> logger) : IListPatronReservationsGateway
{
    private const string Operation = "getPatronHolds in reservations";

    public async Task<IReadOnlyList<StoredReservation>?> ListPatronReservationsAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);

        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(options.Value.ApiBaseAddress, $"patrons/{patronId}/holds?_per_page=-1"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add(KohaHoldJson.EmbedHeader, "biblio,item");

        using var response = await client.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        if (status == 200)
        {
            return ReadHolds(answer) ?? throw KohaFailures.InvalidAnswer(logger, Operation, status);
        }

        if (status == 404 && KohaLoanJson.IsNotFound(answer))
        {
            return null;
        }

        throw KohaFailures.Status(logger, Operation, status);
    }

    /// <summary>A JSON array of holds that <see cref="KohaHoldJson.ReadHold"/> can read; anything else is <c>null</c>.</summary>
    private static List<StoredReservation>? ReadHolds(JsonDocument? answer)
    {
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } holds)
        {
            return null;
        }

        var reservations = new List<StoredReservation>();
        foreach (var hold in holds.EnumerateArray())
        {
            if (KohaHoldJson.ReadHold(hold) is not { } reservation)
            {
                return null;
            }

            reservations.Add(reservation);
        }

        return reservations;
    }
}
