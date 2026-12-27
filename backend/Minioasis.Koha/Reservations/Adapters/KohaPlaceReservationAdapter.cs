using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Outcomes;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Minioasis.Koha.Reservations.Adapters;

/// <summary>
/// The one write of placing a reservation (brief 023, part 3): <c>addHold</c>, which is sent one time and never repeated
/// (part 5; EX-010). Koha's answer is translated here (ER-010). <see cref="KohaTitleShelfAdapter"/> makes the reads.
/// </summary>
/// <remarks>
/// The request is built here, because <c>contracts/holds.openapi.json</c> has no generated client. The path, the method,
/// and the fields come from <c>addHold</c> in <c>contracts/holds.openapi.json</c> (EX-001). No log line holds patron
/// data.
/// </remarks>
internal sealed partial class KohaPlaceReservationAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaPlaceReservationAdapter> logger) : IPlaceReservationGateway
{
    private const string AddHold = "addHold in reservations.place";

    /// <summary>The table of rule 6: Koha's code or status, and the outcome. A code of no row is a refusal for another reason.</summary>
    private static readonly IReadOnlyDictionary<string, PlaceReservationOutcome> RefusalTable =
        new Dictionary<string, PlaceReservationOutcome>(StringComparer.Ordinal)
        {
            ["expired"] = PlaceReservationOutcome.PatronExpired,
            ["hold_limit"] = PlaceReservationOutcome.LimitReached,
            ["tooManyReserves"] = PlaceReservationOutcome.LimitReached,
            ["tooManyReservesToday"] = PlaceReservationOutcome.LimitReached,
            ["noReservesAllowed"] = PlaceReservationOutcome.LimitReached,
            ["tooManyHoldsForThisRecord"] = PlaceReservationOutcome.AlreadyReserved,
            ["itemAlreadyOnHold"] = PlaceReservationOutcome.AlreadyReserved,
            ["debt_limit"] = PlaceReservationOutcome.PatronOwes,
            ["restricted"] = PlaceReservationOutcome.PatronBlocked,
            ["card_lost"] = PlaceReservationOutcome.PatronBlocked,
            ["bad_address"] = PlaceReservationOutcome.PatronBlocked,
        };

    /// <summary>
    /// <c>POST /holds</c> with only the patron, the title, the library of <c>MINIOASIS_KOHA_LIBRARY_ID</c> as the pickup
    /// library, and <c>non_priority</c> <c>true</c>, so that the hold never stops a renewal (decision 11), and without
    /// <c>x-koha-override</c> (rule 5). A 201 is the new reservation. A 409 with an
    /// <c>error_code</c>, and a 403 whose <c>error</c> ends in "Reason: {status}", are a refusal (rule 6).
    /// </summary>
    public async Task<PlaceReservationGatewayResult> PlaceReservationAsync(PatronId patronId, TitleId titleId, CancellationToken cancellationToken)
    {
        var body = new JsonObject
        {
            ["patron_id"] = patronId.Value,
            ["biblio_id"] = titleId.Value,
            ["pickup_library_id"] = options.Value.LibraryId,
            ["non_priority"] = true,
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(options.Value.ApiBaseAddress, "holds"))
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await Client.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        switch (status)
        {
            case 201:
                if (answer?.RootElement is { } root && KohaHoldJson.ReadHold(root) is { } reservation)
                {
                    return PlaceReservationGatewayResult.Placed(reservation);
                }

                logger.LogWarning(
                    "Koha addHold answered 201 for title {TitleId} in reservations.place, but the answer holds no usable hold. " +
                        "The reservation is placed.",
                    titleId.Value);
                throw KohaFailures.InvalidAnswer(logger, AddHold, 201);
            case 409 when Text(answer, "error_code") is { Length: > 0 } code:
                return Refusal(code);
            case 403 when Text(answer, "error") is { } error && RefusalReason().Match(error) is { Success: true } match:
                return Refusal(match.Groups[1].Value);
            default:
                throw KohaFailures.Status(logger, AddHold, status);
        }
    }

    private HttpClient Client => httpClientFactory.CreateClient(KohaClientNames.Api);

    /// <summary>The outcome of the row of rule 6 that names the code, or a refusal for another reason with the code.</summary>
    private static PlaceReservationGatewayResult Refusal(string code) =>
        RefusalTable.TryGetValue(code, out var outcome)
            ? PlaceReservationGatewayResult.Failed(outcome)
            : PlaceReservationGatewayResult.Refused(code);

    private static string? Text(JsonDocument? answer, string name) =>
        answer?.RootElement is { ValueKind: JsonValueKind.Object } root
        && root.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>Koha's error text of a refused hold, such as "Hold cannot be placed. Reason: tooManyReserves" (test Koha, 26.11, 2026-12-11).</summary>
    [GeneratedRegex(@"Reason: (\S+)\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex RefusalReason();
}
