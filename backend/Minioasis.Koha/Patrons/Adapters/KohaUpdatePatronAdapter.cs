using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Results;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Patrons.Adapters;

/// <summary>
/// Reads a patron's category and library (<c>getPatron</c>) and changes the patron (<c>updatePatron</c>), and
/// translates Koha's answers (brief 009, part 3; ER-010). The change is sent one time and is never repeated (EX-010).
/// </summary>
/// <remarks>
/// The requests are built here and not by the generated client. The generated <c>updatePatron</c> writes its body with
/// the serializer settings of the add, which leave out every property that is <c>null</c>; rule 5 needs each empty
/// optional field sent as <c>null</c>, so that Koha clears it. The generated <c>getPatron</c> would read the whole answer
/// into the generated <c>Patron</c> type, where only two fields are needed. The paths, methods, and fields come from
/// <c>getPatron</c> and <c>updatePatron</c> in <c>contracts/patrons.openapi.json</c> (EX-001). No log line holds a field
/// of the patron or Koha's error text, which can repeat the IC (brief 003, part 3, "Logging").
/// </remarks>
internal sealed partial class KohaUpdatePatronAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaUpdatePatronAdapter> logger) : IUpdatePatronGateway
{
    private const string GetPatron = "getPatron";
    private const string UpdatePatron = "updatePatron";
    private const string IcNotUnique = "attribute_not_unique";
    private const string NotFound = "not_found";

    public async Task<StoredPatronGatewayResult> ReadPatronAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);

        using var request = new HttpRequestMessage(HttpMethod.Get, PatronUri(patronId));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        try
        {
            using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
            switch (status)
            {
                case 200:
                    return ReadStoredPatron(answer, patronId) is { } patron
                        ? StoredPatronGatewayResult.Found(patron)
                        : ReadFailed(KohaFailure.InvalidResponse, status);
                case 404 when ErrorCode(answer) == NotFound:
                    return StoredPatronGatewayResult.Failed(GetPatronOutcome.NotFound);
                default:
                    return ReadFailed(KohaStatusFailureMapper.ToFailure(status), status);
            }
        }
        catch (KohaAuthenticationException)
        {
            return ReadFailed(KohaFailure.AuthenticationFailed, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return ReadFailed(KohaFailure.Unavailable, statusCode: null);
        }
        catch (TimeoutException)
        {
            return ReadFailed(KohaFailure.Unavailable, statusCode: null);
        }
    }

    public async Task<UpdatePatronOutcome> UpdatePatronAsync(
        PatronId patronId,
        NewPatron patron,
        string libraryCode,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);
        ArgumentNullException.ThrowIfNull(patron);
        ArgumentException.ThrowIfNullOrEmpty(libraryCode);

        using var request = new HttpRequestMessage(HttpMethod.Put, PatronUri(patronId))
        {
            Content = new StringContent(ToPatron(patron, libraryCode).ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        try
        {
            using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            if (status is 200 or 204)
            {
                // Only the status counts: Koha has saved the change whatever its body holds.
                return UpdatePatronOutcome.Updated;
            }

            using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
            var errorCode = ErrorCode(answer);
            return (status, errorCode) switch
            {
                (400, IcNotUnique) => UpdatePatronOutcome.IcAlreadyRegistered,
                (404, NotFound) => UpdatePatronOutcome.NotFound,
                _ => UpdateFailed(KohaStatusFailureMapper.ToFailure(status), status, KohaErrorCodeLogFilter.Filter(errorCode)),
            };
        }
        catch (KohaAuthenticationException)
        {
            return UpdateFailed(KohaFailure.AuthenticationFailed, statusCode: null, errorCode: null);
        }
        catch (HttpRequestException)
        {
            return UpdateFailed(KohaFailure.Unavailable, statusCode: null, errorCode: null);
        }
        catch (TimeoutException)
        {
            return UpdateFailed(KohaFailure.Unavailable, statusCode: null, errorCode: null);
        }
    }

    /// <summary>
    /// The body of rule 5, and no other field: the mapping of brief 003, part 3, without <c>userid</c>, with each absent
    /// optional field as <c>null</c>; <c>preferred_name</c> as the first name; the IC as the one extended attribute; and
    /// the patron's current library. Koha therefore keeps the card number and <c>userid</c>.
    /// </summary>
    private static JsonObject ToPatron(NewPatron patron, string libraryCode) => new()
    {
        ["firstname"] = patron.FirstName,
        ["surname"] = patron.LastName,
        ["other_name"] = patron.ChineseName,
        ["date_enrolled"] = Date(patron.DateEnrolled),
        ["expiry_date"] = Date(patron.ExpiryDate),
        ["category_id"] = patron.PatronTypeId,
        ["statistics_1"] = patron.GroupId,
        ["gender"] = patron.Gender == PatronGender.Male ? "M" : "F",
        ["extended_attributes"] = new JsonArray(new JsonObject
        {
            ["type"] = KohaPatronAttributeTypes.Ic,
            ["value"] = patron.Ic,
        }),
        ["phone"] = patron.Mobile,
        ["email"] = patron.Email,
        ["address"] = patron.AddressLine1,
        ["address2"] = patron.AddressLine2,
        ["city"] = patron.City,
        ["state"] = patron.State,
        ["postal_code"] = patron.Postcode,
        ["country"] = patron.Country,
        ["staff_notes"] = patron.Note,
        ["preferred_name"] = patron.FirstName,
        ["library_id"] = libraryCode,
    };

    private static string Date(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private Uri PatronUri(PatronId patronId) => new(options.Value.ApiBaseAddress, $"patrons/{patronId}");

    /// <summary>
    /// A JSON object whose <c>patron_id</c> is the requested number, with <c>category_id</c> and <c>library_id</c> as
    /// strings that are not empty, is the patron. Any other answer is an invalid response: without the category, rule 4
    /// cannot be checked, and without the library, the change cannot keep it.
    /// </summary>
    private static StoredPatron? ReadStoredPatron(JsonDocument? answer, PatronId patronId)
    {
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Object } patron)
        {
            return null;
        }

        var properties = ReadableJson.Properties(patron);
        return properties.TryGetValue("patron_id", out var idProperty)
            && idProperty.ValueKind == JsonValueKind.Number
            && idProperty.TryGetInt32(out var number)
            && number == patronId.Value
            && ReadableJson.Text(properties, "category_id") is { Length: > 0 } categoryCode
            && ReadableJson.Text(properties, "library_id") is { Length: > 0 } libraryCode
                ? new StoredPatron(categoryCode, libraryCode)
                : null;
    }

    /// <summary>The <c>error_code</c> of an error answer, or <c>null</c> when it has none that can be read.</summary>
    private static string? ErrorCode(JsonDocument? answer) =>
        answer?.RootElement is { ValueKind: JsonValueKind.Object } root
            ? ReadableJson.Text(ReadableJson.Properties(root), "error_code")
            : null;

    private StoredPatronGatewayResult ReadFailed(KohaFailure failure, int? statusCode)
    {
        LogFailure(GetPatron, KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode, kohaErrorCode: null);
        return StoredPatronGatewayResult.Failed(failure switch
        {
            KohaFailure.AuthenticationFailed => GetPatronOutcome.AuthenticationFailed,
            KohaFailure.Unavailable => GetPatronOutcome.Unavailable,
            _ => GetPatronOutcome.InvalidResponse,
        });
    }

    private UpdatePatronOutcome UpdateFailed(KohaFailure failure, int? statusCode, string? errorCode)
    {
        LogFailure(UpdatePatron, KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode, errorCode);
        return failure switch
        {
            KohaFailure.AuthenticationFailed => UpdatePatronOutcome.AuthenticationFailed,
            KohaFailure.Unavailable => UpdatePatronOutcome.Unavailable,
            _ => UpdatePatronOutcome.InvalidResponse,
        };
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha {KohaOperation} failed in patrons.update: {ErrorCode}, Koha status {KohaStatus}, Koha error_code {KohaErrorCode}.")]
    private partial void LogFailure(string kohaOperation, string errorCode, int? kohaStatus, string? kohaErrorCode);
}
