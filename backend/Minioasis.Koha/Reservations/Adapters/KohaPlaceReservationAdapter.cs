using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Outcomes;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Loans.Adapters;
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
/// The Koha requests of placing a reservation (brief 023, part 3): <c>getBiblioItems</c> reads the title's copies,
/// <c>listHolds</c> reads the title's current holds, and <c>addHold</c> makes the one write, which is sent one time
/// and never repeated (part 5; EX-010). Koha's answers are translated here (ER-010).
/// </summary>
/// <remarks>
/// The requests are built here and not by the generated clients, for two reasons. The generated methods cannot send
/// <c>x-koha-embed</c>, which <c>backend/nswag.json</c> excludes. And a generated <c>addHold</c> would throw for Koha's 403,
/// whose error text holds the reason of a refusal (rule 6). The paths, methods, parameters, and fields come from
/// <c>getBiblioItems</c> in <c>contracts/biblios.openapi.json</c> and from <c>listHolds</c> and <c>addHold</c> in
/// <c>contracts/holds.openapi.json</c> (EX-001). No log line holds patron data.
/// </remarks>
internal sealed partial class KohaPlaceReservationAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaPlaceReservationAdapter> logger) : IPlaceReservationGateway
{
    private const string GetBiblioItems = "getBiblioItems in reservations.place";
    private const string ListHolds = "listHolds in reservations.place";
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
    /// <c>GET /biblios/{biblio_id}/items</c> with the title embedded and Koha's paging turned off. A 404 whose
    /// <c>error_code</c> is <c>not_found</c> is a title that Koha does not have, and gives <c>null</c> (rule 3). Each
    /// item needs a positive <c>item_id</c>, and <c>lost_status</c>, <c>withdrawn</c>, and <c>not_for_loan_status</c>
    /// as whole numbers; anything else is an invalid response, so that no copy is left out. A copy is checked out when
    /// its <c>checked_out_date</c> is a string. The title is that of the first embedded <c>biblio</c>.
    /// </summary>
    public async Task<TitleCopies?> ListTitleCopiesAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        using var request = Get($"biblios/{titleId}/items?_per_page=-1");
        request.Headers.Add(KohaHoldJson.EmbedHeader, "biblio.title");
        using var response = await Client.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        if (status == 404 && KohaLoanJson.IsNotFound(answer))
        {
            return null;
        }

        if (status != 200)
        {
            throw KohaFailures.Status(logger, GetBiblioItems, status);
        }

        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } items)
        {
            throw KohaFailures.InvalidAnswer(logger, GetBiblioItems, status);
        }

        string? title = null;
        var copies = new List<TitleCopy>();
        foreach (var item in items.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object
                || KohaHoldJson.PositiveNumber(item, "item_id") is not { } number
                || !ItemId.TryCreate(number, out var itemId)
                || WholeNumber(item, "lost_status") is not { } lost
                || WholeNumber(item, "withdrawn") is not { } withdrawn
                || WholeNumber(item, "not_for_loan_status") is not { } notForLoan)
            {
                throw KohaFailures.InvalidAnswer(logger, GetBiblioItems, status);
            }

            title ??= KohaHoldJson.Embedded(item, "biblio") is { } biblio ? KohaHoldJson.TextOrNull(biblio, "title") : null;
            var checkedOut = item.TryGetProperty("checked_out_date", out var date) && date.ValueKind == JsonValueKind.String;
            copies.Add(new TitleCopy(itemId, lost, withdrawn, notForLoan, checkedOut));
        }

        return new TitleCopies(title, copies);
    }

    /// <summary>
    /// <c>GET /holds?biblio_id={id}&amp;_match=exact</c> with Koha's paging turned off: every current hold of the title
    /// (rule 4). Without <c>_match=exact</c>, Koha would also return the holds of every title whose number contains this
    /// one, such as 866 for 86 (test Koha, 26.11, 2026-12-26).
    /// </summary>
    public async Task<IReadOnlyList<StoredReservation>> ListTitleReservationsAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        using var request = Get($"holds?biblio_id={titleId}&_match=exact&_per_page=-1");
        using var response = await Client.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        if (status != 200)
        {
            throw KohaFailures.Status(logger, ListHolds, status);
        }

        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        return KohaHoldJson.ReadHolds(answer) ?? throw KohaFailures.InvalidAnswer(logger, ListHolds, status);
    }

    /// <summary>
    /// <c>POST /holds</c> with only the patron, the title, and the library of <c>MINIOASIS_KOHA_LIBRARY_ID</c> as the
    /// pickup library, and without <c>x-koha-override</c> (rule 5). A 201 is the new reservation. A 409 with an
    /// <c>error_code</c>, and a 403 whose <c>error</c> ends in "Reason: {status}", are a refusal (rule 6).
    /// </summary>
    public async Task<PlaceReservationGatewayResult> PlaceReservationAsync(PatronId patronId, TitleId titleId, CancellationToken cancellationToken)
    {
        var body = new JsonObject
        {
            ["patron_id"] = patronId.Value,
            ["biblio_id"] = titleId.Value,
            ["pickup_library_id"] = options.Value.LibraryId,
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

    private HttpRequestMessage Get(string pathAndQuery)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, new Uri(options.Value.ApiBaseAddress, pathAndQuery));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return request;
    }

    /// <summary>The outcome of the row of rule 6 that names the code, or a refusal for another reason with the code.</summary>
    private static PlaceReservationGatewayResult Refusal(string code) =>
        RefusalTable.TryGetValue(code, out var outcome)
            ? PlaceReservationGatewayResult.Failed(outcome)
            : PlaceReservationGatewayResult.Refused(code);

    private static int? WholeNumber(JsonElement properties, string name) =>
        properties.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)
            ? number
            : null;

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
