using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Outcomes;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Authentication.Exceptions;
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
/// and never repeated (part 5; EX-010). Koha's answers are translated into outcomes here (ER-010).
/// </summary>
/// <remarks>
/// The requests are built here and not by the generated clients, for two reasons. The generated methods cannot send
/// <c>x-koha-embed</c>, which <c>backend/nswag.json</c> excludes. And the generated <c>addHold</c> throws for Koha's 403,
/// whose error text holds the reason of a refusal (rule 6). The paths, methods, parameters, and fields come from
/// <c>getBiblioItems</c> in <c>contracts/biblios.openapi.json</c> and from <c>listHolds</c> and <c>addHold</c> in
/// <c>contracts/holds.openapi.json</c> (EX-001). No log line holds patron data.
/// </remarks>
internal sealed partial class KohaPlaceReservationAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaPlaceReservationAdapter> logger) : IPlaceReservationGateway
{
    private const string GetBiblioItems = "getBiblioItems";
    private const string ListHolds = "listHolds";
    private const string AddHold = "addHold";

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
    /// <c>error_code</c> is <c>not_found</c> is <see cref="ListTitleCopiesOutcome.TitleNotFound"/> (rule 3).
    /// </summary>
    public async Task<ListTitleCopiesGatewayResult> ListTitleCopiesAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(titleId);

        using var request = Get($"biblios/{titleId}/items?_per_page=-1");
        request.Headers.Add(KohaHoldJson.EmbedHeader, "biblio.title");
        try
        {
            using var response = await Client.SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
            if (status == 200)
            {
                return ReadCopies(answer) is { } read
                    ? ListTitleCopiesGatewayResult.Listed(read.Title, read.Copies)
                    : CopiesFailed(KohaFailure.InvalidResponse, status);
            }

            return status == 404 && KohaLoanJson.IsNotFound(answer)
                ? ListTitleCopiesGatewayResult.Failed(ListTitleCopiesOutcome.TitleNotFound)
                : CopiesFailed(KohaStatusFailureMapper.ToFailure(status), status);
        }
        catch (KohaAuthenticationException)
        {
            return CopiesFailed(KohaFailure.AuthenticationFailed, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return CopiesFailed(KohaFailure.Unavailable, statusCode: null);
        }
        catch (TimeoutException)
        {
            return CopiesFailed(KohaFailure.Unavailable, statusCode: null);
        }
    }

    /// <summary><c>GET /holds?biblio_id={id}</c> with Koha's paging turned off: every current hold of the title (rule 4).</summary>
    public async Task<ListGatewayResult<StoredReservation>> ListTitleReservationsAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(titleId);

        using var request = Get($"holds?biblio_id={titleId}&_per_page=-1");
        try
        {
            using var response = await Client.SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            if (status != 200)
            {
                return HoldsFailed(KohaStatusFailureMapper.ToFailure(status), status);
            }

            using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
            return ReadHolds(answer) is { } holds
                ? ListGatewayResult<StoredReservation>.Listed(holds)
                : HoldsFailed(KohaFailure.InvalidResponse, status);
        }
        catch (KohaAuthenticationException)
        {
            return HoldsFailed(KohaFailure.AuthenticationFailed, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return HoldsFailed(KohaFailure.Unavailable, statusCode: null);
        }
        catch (TimeoutException)
        {
            return HoldsFailed(KohaFailure.Unavailable, statusCode: null);
        }
    }

    /// <summary>
    /// <c>POST /holds</c> with only the patron, the title, and the library of <c>MINIOASIS_KOHA_LIBRARY_ID</c> as the
    /// pickup library, and without <c>x-koha-override</c> (rule 5). A 201 is the new reservation. A 409 with an
    /// <c>error_code</c>, and a 403 whose <c>error</c> ends in "Reason: {status}", are a refusal (rule 6).
    /// </summary>
    public async Task<PlaceReservationGatewayResult> PlaceReservationAsync(PatronId patronId, TitleId titleId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);
        ArgumentNullException.ThrowIfNull(titleId);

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

        try
        {
            using var response = await Client.SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
            switch (status)
            {
                case 201:
                    return answer?.RootElement is { } root && KohaHoldJson.ReadHold(root) is { } reservation
                        ? PlaceReservationGatewayResult.Placed(reservation)
                        : PlacedWithoutUsableAnswer(titleId);
                case 409 when Text(answer, "error_code") is { Length: > 0 } code:
                    return Refusal(code);
                case 403 when Text(answer, "error") is { } error && RefusalReason().Match(error) is { Success: true } match:
                    return Refusal(match.Groups[1].Value);
                default:
                    return PlaceFailed(KohaStatusFailureMapper.ToFailure(status), status);
            }
        }
        catch (KohaAuthenticationException)
        {
            return PlaceFailed(KohaFailure.AuthenticationFailed, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return PlaceFailed(KohaFailure.Unavailable, statusCode: null);
        }
        catch (TimeoutException)
        {
            return PlaceFailed(KohaFailure.Unavailable, statusCode: null);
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

    /// <summary>
    /// A JSON array of items, each with a positive <c>item_id</c>, and with <c>lost_status</c>, <c>withdrawn</c>, and
    /// <c>not_for_loan_status</c> as whole numbers. A copy is checked out when its <c>checked_out_date</c> is a string.
    /// The title is that of the first embedded <c>biblio</c>. Anything else is <c>null</c>: no copy is left out.
    /// </summary>
    private static (string? Title, List<TitleCopy> Copies)? ReadCopies(JsonDocument? answer)
    {
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } items)
        {
            return null;
        }

        string? title = null;
        var copies = new List<TitleCopy>();
        foreach (var item in items.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var properties = ReadableJson.Properties(item);
            if (KohaHoldJson.PositiveNumber(properties, "item_id") is not { } number
                || !ItemId.TryCreate(number, out var itemId)
                || WholeNumber(properties, "lost_status") is not { } lost
                || WholeNumber(properties, "withdrawn") is not { } withdrawn
                || WholeNumber(properties, "not_for_loan_status") is not { } notForLoan)
            {
                return null;
            }

            title ??= KohaHoldJson.Embedded(properties, "biblio") is { } biblio ? KohaHoldJson.TextOrNull(biblio, "title") : null;
            copies.Add(new TitleCopy(itemId, lost, withdrawn, notForLoan, ReadableJson.Text(properties, "checked_out_date") is not null));
        }

        return (title, copies);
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

    private static int? WholeNumber(IReadOnlyDictionary<string, JsonElement> properties, string name) =>
        properties.TryGetValue(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)
            ? number
            : null;

    private static string? Text(JsonDocument? answer, string name) =>
        answer?.RootElement is { ValueKind: JsonValueKind.Object } root ? ReadableJson.Text(ReadableJson.Properties(root), name) : null;

    private PlaceReservationGatewayResult PlacedWithoutUsableAnswer(TitleId titleId)
    {
        LogPlacedWithoutUsableAnswer(titleId.Value);
        return PlaceFailed(KohaFailure.InvalidResponse, statusCode: 201);
    }

    private ListTitleCopiesGatewayResult CopiesFailed(KohaFailure failure, int? statusCode)
    {
        Log(GetBiblioItems, failure, statusCode);
        return ListTitleCopiesGatewayResult.Failed(failure switch
        {
            KohaFailure.AuthenticationFailed => ListTitleCopiesOutcome.AuthenticationFailed,
            KohaFailure.Unavailable => ListTitleCopiesOutcome.Unavailable,
            _ => ListTitleCopiesOutcome.InvalidResponse,
        });
    }

    private ListGatewayResult<StoredReservation> HoldsFailed(KohaFailure failure, int? statusCode)
    {
        Log(ListHolds, failure, statusCode);
        return ListGatewayResult<StoredReservation>.Failed(KohaFailureListOutcomeMapper.ToListOutcome(failure));
    }

    private PlaceReservationGatewayResult PlaceFailed(KohaFailure failure, int? statusCode)
    {
        Log(AddHold, failure, statusCode);
        return PlaceReservationGatewayResult.Failed(failure switch
        {
            KohaFailure.AuthenticationFailed => PlaceReservationOutcome.AuthenticationFailed,
            KohaFailure.Unavailable => PlaceReservationOutcome.Unavailable,
            _ => PlaceReservationOutcome.InvalidResponse,
        });
    }

    private void Log(string operation, KohaFailure failure, int? statusCode) =>
        LogFailure(operation, KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode);

    /// <summary>Koha's error text of a refused hold, such as "Hold cannot be placed. Reason: tooManyReserves" (test Koha, 26.11, 2026-12-11).</summary>
    [GeneratedRegex(@"Reason: (\S+)\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex RefusalReason();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha {KohaOperation} failed in reservations.place: {ErrorCode}, Koha status {KohaStatus}.")]
    private partial void LogFailure(string kohaOperation, string errorCode, int? kohaStatus);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha addHold answered 201 for title {TitleId} in reservations.place, but the answer holds no usable hold. " +
            "The reservation is placed.")]
    private partial void LogPlacedWithoutUsableAnswer(int titleId);
}
