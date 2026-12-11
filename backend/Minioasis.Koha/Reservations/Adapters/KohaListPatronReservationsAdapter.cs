using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Outcomes;
using Minioasis.Application.Reservations.Results;
using Minioasis.Koha.Authentication.Exceptions;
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
/// embedded, and translates Koha's answer into an outcome (brief 023, part 3; ER-010).
/// </summary>
/// <remarks>
/// The request is built here and not by the generated client, because the generated method cannot send
/// <c>x-koha-embed</c>. The path, the parameter, and the header come from <c>getPatronHolds</c> in
/// <c>contracts/holds.openapi.json</c> (EX-001). <c>_per_page=-1</c> turns off Koha's paging: the patron type's
/// reservation limit bounds the list (EX-014).
/// </remarks>
internal sealed partial class KohaListPatronReservationsAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaListPatronReservationsAdapter> logger) : IListPatronReservationsGateway
{
    public async Task<ListPatronReservationsGatewayResult> ListPatronReservationsAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);

        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(options.Value.ApiBaseAddress, $"patrons/{patronId}/holds?_per_page=-1"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add(KohaHoldJson.EmbedHeader, "biblio,item");

        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
            if (status == 200)
            {
                return ReadHolds(answer) is { } holds
                    ? ListPatronReservationsGatewayResult.Listed(holds)
                    : Failed(KohaFailure.InvalidResponse, status);
            }

            if (status == 404 && KohaLoanJson.IsNotFound(answer))
            {
                return ListPatronReservationsGatewayResult.Failed(ListPatronReservationsOutcome.PatronNotFound);
            }

            return Failed(KohaStatusFailureMapper.ToFailure(status), status);
        }
        catch (KohaAuthenticationException)
        {
            return Failed(KohaFailure.AuthenticationFailed, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return Failed(KohaFailure.Unavailable, statusCode: null);
        }
        catch (TimeoutException)
        {
            return Failed(KohaFailure.Unavailable, statusCode: null);
        }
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

    private ListPatronReservationsGatewayResult Failed(KohaFailure failure, int? statusCode)
    {
        LogFailure(KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode);
        return ListPatronReservationsGatewayResult.Failed(failure switch
        {
            KohaFailure.AuthenticationFailed => ListPatronReservationsOutcome.AuthenticationFailed,
            KohaFailure.Unavailable => ListPatronReservationsOutcome.Unavailable,
            _ => ListPatronReservationsOutcome.InvalidResponse,
        });
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha getPatronHolds failed in reservations: {ErrorCode}, Koha status {KohaStatus}.")]
    private partial void LogFailure(string errorCode, int? kohaStatus);
}
