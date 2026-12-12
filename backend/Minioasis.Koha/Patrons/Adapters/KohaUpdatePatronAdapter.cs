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
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Patrons.Adapters;

/// <summary>
/// Reads the patron with its extended attributes (<c>getPatron</c>) and changes the patron (<c>updatePatron</c>), and
/// translates Koha's answers (brief 009, part 3; brief 028, rule 4; ER-010). The change is sent one time and is never
/// repeated (EX-010).
/// </summary>
/// <remarks>
/// The requests are built here and not by the generated client. The generated <c>updatePatron</c> writes its body with
/// the serializer settings of the add, which leave out every property that is <c>null</c>; rule 5 needs each empty
/// optional field sent as <c>null</c>, so that Koha clears it. The generated <c>getPatron</c> cannot send
/// <c>x-koha-embed</c>, and would read the whole answer into the generated <c>Patron</c> type, where only the fields
/// that the edit sends back are needed. The paths, methods, and fields come from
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
        request.Headers.Add(KohaPatronJson.EmbedHeader, KohaPatronJson.ExtendedAttributes);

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
        PatronDetails details,
        StoredPatron stored,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(stored);

        using var request = new HttpRequestMessage(HttpMethod.Put, PatronUri(patronId))
        {
            Content = new StringContent(ToPatron(details, stored).ToJsonString(), Encoding.UTF8, "application/json"),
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
    /// The body of brief 009, rule 5, and no other field: the mapping of brief 003, part 3, without <c>userid</c>, with
    /// each absent optional field as <c>null</c>; <c>preferred_name</c> as the first name; and the patron's current
    /// library. The category, both dates, and <c>statistics_1</c> are sent as Koha holds them, and the extended
    /// attributes are every stored attribute other than the IC, followed by the new IC (brief 028, rule 4): Koha
    /// replaces all of a patron's attributes with the ones sent. Koha therefore keeps the card number and <c>userid</c>.
    /// </summary>
    private static JsonObject ToPatron(PatronDetails details, StoredPatron stored)
    {
        var attributes = new JsonArray();
        foreach (var attribute in stored.Attributes.Where(attribute => attribute.Type != KohaPatronAttributeTypes.Ic))
        {
            attributes.Add(new JsonObject { ["type"] = attribute.Type, ["value"] = attribute.Value });
        }

        attributes.Add(new JsonObject { ["type"] = KohaPatronAttributeTypes.Ic, ["value"] = details.Ic });

        return new JsonObject
        {
            ["firstname"] = details.FirstName,
            ["surname"] = details.LastName,
            ["other_name"] = details.ChineseName,
            ["date_enrolled"] = stored.DateEnrolled,
            ["expiry_date"] = stored.ExpiryDate,
            ["category_id"] = stored.CategoryCode,
            ["statistics_1"] = stored.Group,
            ["gender"] = details.Gender == PatronGender.Male ? "M" : "F",
            ["extended_attributes"] = attributes,
            ["phone"] = details.Mobile,
            ["email"] = details.Email,
            ["address"] = details.AddressLine1,
            ["address2"] = details.AddressLine2,
            ["city"] = details.City,
            ["state"] = details.State,
            ["postal_code"] = details.Postcode,
            ["country"] = details.Country,
            ["staff_notes"] = details.Note,
            ["preferred_name"] = details.FirstName,
            ["library_id"] = stored.LibraryCode,
        };
    }

    private Uri PatronUri(PatronId patronId) => new(options.Value.ApiBaseAddress, $"patrons/{patronId}");

    /// <summary>
    /// A JSON object whose <c>patron_id</c> is the requested number, with <c>category_id</c> and <c>library_id</c> as
    /// strings that are not empty, <c>date_enrolled</c>, <c>expiry_date</c>, and <c>statistics_1</c> each as a string or
    /// <c>null</c>, and <c>extended_attributes</c> as an array of objects whose <c>type</c> and <c>value</c> are
    /// strings, is the patron. Any other answer is an invalid response, and nothing is written: without the category,
    /// brief 009, rule 4, cannot be checked, and a value that cannot be read could not be sent back unchanged (brief
    /// 028, rule 4).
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
            && TryTextOrNull(properties, "date_enrolled", out var dateEnrolled)
            && TryTextOrNull(properties, "expiry_date", out var expiryDate)
            && TryTextOrNull(properties, "statistics_1", out var group)
            && TryAttributes(properties, out var attributes)
                ? new StoredPatron(categoryCode, libraryCode, dateEnrolled, expiryDate, group, attributes)
                : null;
    }

    /// <summary>Whether the property is present and is <c>null</c> or a string that can be read.</summary>
    private static bool TryTextOrNull(IReadOnlyDictionary<string, JsonElement> properties, string name, out string? value)
    {
        value = null;
        if (!properties.TryGetValue(name, out var element))
        {
            return false;
        }

        if (element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        value = ReadableJson.Text(element);
        return value is not null;
    }

    /// <summary>Every extended attribute, or false when the array or one of its entries cannot be read.</summary>
    private static bool TryAttributes(IReadOnlyDictionary<string, JsonElement> properties, out IReadOnlyList<PatronAttribute> attributes)
    {
        attributes = [];
        if (!properties.TryGetValue(KohaPatronJson.ExtendedAttributes, out var array) || array.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        var read = new List<PatronAttribute>();
        foreach (var element in array.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            var attribute = ReadableJson.Properties(element);
            if (ReadableJson.Text(attribute, "type") is not { Length: > 0 } type || ReadableJson.Text(attribute, "value") is not { } value)
            {
                return false;
            }

            read.Add(new PatronAttribute(type, value));
        }

        attributes = read;
        return true;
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
