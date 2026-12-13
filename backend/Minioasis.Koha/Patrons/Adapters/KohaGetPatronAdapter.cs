using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.Results;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Loans.Adapters;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Minioasis.Koha.Patrons.Adapters;

/// <summary>
/// Reads one patron with its extended attributes from Koha (<c>getPatron</c>), and translates Koha's answer into an
/// outcome (brief 003, part 3; brief 017, part 3; ER-010).
/// </summary>
/// <remarks>
/// The request is built here and not by the generated client, for two reasons. The generated method cannot send
/// <c>x-koha-embed</c>, which <c>backend/nswag.json</c> excludes because NSwag 14.7.1 generates code for it that does
/// not compile (brief 003, part 7). And the generated method reads the whole answer into the generated <c>Patron</c>
/// type, so a field whose JSON type differs from Koha's contract would fail the whole read; brief 003, part 3, instead
/// passes each field on when it is a string that is not empty and as <c>null</c> otherwise, so that a record that
/// lacks a field is still shown. The path, the method, and the header come from <c>getPatron</c> in
/// <c>contracts/patrons.openapi.json</c> (EX-001), and only the fields that part 3 and brief 017 name, the booked
/// patron type of brief 029, and the termination and the deferrals of brief 030, are read from the answer.
/// </remarks>
internal sealed partial class KohaGetPatronAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaGetPatronAdapter> logger) : IGetPatronGateway
{
    public async Task<GetPatronGatewayResult> GetPatronAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);

        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(options.Value.ApiBaseAddress, $"patrons/{patronId}"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add(KohaPatronJson.EmbedHeader, KohaPatronJson.ExtendedAttributes);

        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            if (status == 200)
            {
                using var patron = await KohaJsonBody.ReadAsync(response, cancellationToken);
                return ToResult(patron, patronId);
            }

            if (status == 404)
            {
                using var error = await KohaJsonBody.ReadAsync(response, cancellationToken);
                if (IsNotFound(error))
                {
                    return GetPatronGatewayResult.Failed(GetPatronOutcome.NotFound);
                }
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

    /// <summary>
    /// Whether the <c>error_code</c> of a 404 is <c>not_found</c>. When the search for <c>error_code</c> meets a property
    /// name that cannot be read, it is not, and the 404 is an invalid response.
    /// </summary>
    private static bool IsNotFound(JsonDocument? error)
    {
        try
        {
            return error?.RootElement is { ValueKind: JsonValueKind.Object } root
                && root.TryGetProperty("error_code", out var code)
                && code.ValueKind == JsonValueKind.String
                && code.ValueEquals("not_found");
        }
        catch (InvalidOperationException)
        {
            // System.Text.Json throws InvalidOperationException when a property name or a string value holds an
            // unpaired surrogate escape such as \ud800, or bytes that are not valid UTF-8.
            return false;
        }
    }

    /// <summary>
    /// A JSON object whose <c>patron_id</c> is the requested number and whose <c>expired</c> is a boolean is the
    /// patron. <c>expired</c> is passed on as Koha reports it and never computed from the expiry date (brief 017, rule
    /// 1); without it the answer is an invalid response, as in the search of brief 006, because the page cannot show
    /// the status. Each other field is passed on when it is a string that is not empty, and is <c>null</c> otherwise,
    /// so that a record that lacks a field is still shown. <c>updated_on</c> is passed on as the time of the last change
    /// when it is a date-time in Koha's format, at Koha's offset, and is <c>null</c> otherwise (brief 034, step 6).
    /// When a property name or a string value that this read meets cannot be read, the answer is an invalid response,
    /// and not a field that is <c>null</c>: <c>null</c> would show staff a dash for text that Koha holds.
    /// </summary>
    private GetPatronGatewayResult ToResult(JsonDocument? document, PatronId patronId) =>
        ReadPatron(document, patronId) is { } patron
            ? GetPatronGatewayResult.Found(patron)
            : Failed(KohaFailure.InvalidResponse, statusCode: 200);

    private static GetPatronResponse? ReadPatron(JsonDocument? document, PatronId patronId)
    {
        try
        {
            return document?.RootElement is { ValueKind: JsonValueKind.Object } patron
                && patron.TryGetProperty("patron_id", out var idProperty)
                && idProperty.ValueKind == JsonValueKind.Number
                && idProperty.TryGetInt32(out var number)
                && number == patronId.Value
                && patron.TryGetProperty("expired", out var expired)
                && expired.ValueKind is (JsonValueKind.True or JsonValueKind.False)
                    ? ToPatron(patron, patronId, expired.GetBoolean())
                    : null;
        }
        catch (InvalidOperationException)
        {
            // System.Text.Json throws InvalidOperationException when a property name or a string
            // value holds an unpaired surrogate escape such as \ud800, or bytes that are not valid UTF-8. The catch
            // covers only the reads of the parsed answer.
            return null;
        }
    }

    private static GetPatronResponse ToPatron(JsonElement patron, PatronId patronId, bool expired)
    {
        var nextType = KohaPatronJson.NextType(patron);
        return new(
            patronId.ToString(),
            CardNumber: KohaPatronJson.Text(patron, "cardnumber"),
            FirstName: KohaPatronJson.Text(patron, "firstname"),
            LastName: KohaPatronJson.Text(patron, "surname"),
            ChineseName: KohaPatronJson.Text(patron, "other_name"),
            DateEnrolled: KohaPatronJson.Text(patron, "date_enrolled"),
            ExpiryDate: KohaPatronJson.Text(patron, "expiry_date"),
            PatronTypeId: KohaPatronJson.Text(patron, "category_id"),
            Gender: KohaPatronJson.Gender(patron),
            Ic: KohaPatronJson.Ic(patron),
            Mobile: KohaPatronJson.Text(patron, "phone"),
            Email: KohaPatronJson.Text(patron, "email"),
            AddressLine1: KohaPatronJson.Text(patron, "address"),
            AddressLine2: KohaPatronJson.Text(patron, "address2"),
            City: KohaPatronJson.Text(patron, "city"),
            State: KohaPatronJson.Text(patron, "state"),
            Postcode: KohaPatronJson.Text(patron, "postal_code"),
            Country: KohaPatronJson.Text(patron, "country"),
            Note: KohaPatronJson.Text(patron, "staff_notes"),
            Expired: expired,
            NextPatronTypeId: nextType?.PatronTypeId,
            NextPatronTypeFrom: nextType?.From,
            Termination: KohaPatronJson.Termination(patron),
            Deferrals: KohaPatronJson.Deferrals(patron),
            LastModified: KohaLoanJson.DateTime(ReadableJson.Properties(patron), "updated_on"));
    }

    private GetPatronGatewayResult Failed(KohaFailure failure, int? statusCode)
    {
        LogFailure(KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode);
        return GetPatronGatewayResult.Failed(failure switch
        {
            KohaFailure.AuthenticationFailed => GetPatronOutcome.AuthenticationFailed,
            KohaFailure.Unavailable => GetPatronOutcome.Unavailable,
            _ => GetPatronOutcome.InvalidResponse,
        });
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha getPatron failed in patrons.get: {ErrorCode}, Koha status {KohaStatus}.")]
    private partial void LogFailure(string errorCode, int? kohaStatus);
}
