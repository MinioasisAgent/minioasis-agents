using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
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
/// of the patron or Koha's error text, which can repeat the ID (brief 003, part 3, "Logging").
/// </remarks>
internal sealed class KohaUpdatePatronAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaUpdatePatronAdapter> logger) : IUpdatePatronGateway
{
    private const string GetPatron = "getPatron in patrons.update";
    private const string UpdatePatron = "updatePatron in patrons.update";
    private const string IdNumberNotUnique = "attribute_not_unique";
    private const string NotFound = "not_found";

    /// <summary>
    /// A JSON object whose <c>patron_id</c> is the requested number, with <c>category_id</c> and <c>library_id</c> as
    /// strings that are not empty, <c>date_enrolled</c>, <c>expiry_date</c>, and <c>statistics_1</c> each as a string or
    /// <c>null</c>, and <c>extended_attributes</c> as an array of objects whose <c>type</c> and <c>value</c> are
    /// strings, is the patron. Any other answer is an invalid response, and nothing is written: without the category,
    /// brief 009, rule 4, cannot be checked, and a value that cannot be read could not be sent back unchanged (brief
    /// 028, rule 4).
    /// </summary>
    public async Task<StoredPatron?> ReadPatronAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, PatronUri(patronId));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add(KohaPatronJson.EmbedHeader, KohaPatronJson.ExtendedAttributes);

        using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        if (status == 404 && ErrorCode(answer) == NotFound)
        {
            return null;
        }

        if (status != 200)
        {
            throw KohaFailures.Status(logger, GetPatron, status);
        }

        if (answer?.RootElement is not { ValueKind: JsonValueKind.Object } patron
            || !patron.TryGetProperty("patron_id", out var idProperty)
            || idProperty.ValueKind != JsonValueKind.Number
            || !idProperty.TryGetInt32(out var number)
            || number != patronId.Value
            || Text(patron, "category_id") is not { Length: > 0 } categoryCode
            || Text(patron, "library_id") is not { Length: > 0 } libraryCode
            || !TryTextOrNull(patron, "date_enrolled", out var dateEnrolled)
            || !TryTextOrNull(patron, "expiry_date", out var expiryDate)
            || !TryTextOrNull(patron, "statistics_1", out var group)
            || !patron.TryGetProperty(KohaPatronJson.ExtendedAttributes, out var array)
            || array.ValueKind != JsonValueKind.Array)
        {
            throw KohaFailures.InvalidAnswer(logger, GetPatron, status);
        }

        var attributes = new List<PatronAttribute>();
        foreach (var element in array.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object
                || Text(element, "type") is not { Length: > 0 } type
                || Text(element, "value") is not { } value)
            {
                throw KohaFailures.InvalidAnswer(logger, GetPatron, status);
            }

            attributes.Add(new PatronAttribute(type, value));
        }

        return new StoredPatron(categoryCode, libraryCode, dateEnrolled, expiryDate, group, attributes);
    }

    /// <summary>
    /// Sends the body of brief 009, rule 5, and no other field: the mapping of brief 003, part 3, without <c>userid</c>,
    /// with each absent optional field as <c>null</c>; <c>preferred_name</c> as the first name; and the patron's current
    /// library. The category, both dates, and <c>statistics_1</c> are sent as Koha holds them, and the extended
    /// attributes are every stored attribute other than the ID, an old attribute <c>IC</c> included, followed by the new
    /// ID (brief 028, rule 4; brief 054, rule 3): Koha replaces all of a patron's attributes with the ones sent. Koha
    /// therefore keeps the card number and <c>userid</c>.
    /// </summary>
    public async Task<UpdatePatronOutcome> UpdatePatronAsync(
        PatronId patronId,
        PatronDetails details,
        StoredPatron stored,
        CancellationToken cancellationToken)
    {
        var attributes = new JsonArray();
        foreach (var attribute in stored.Attributes.Where(attribute => attribute.Type != KohaPatronAttributeTypes.IdNumber))
        {
            attributes.Add(new JsonObject { ["type"] = attribute.Type, ["value"] = attribute.Value });
        }

        attributes.Add(new JsonObject { ["type"] = KohaPatronAttributeTypes.IdNumber, ["value"] = details.IdNumber });

        var body = new JsonObject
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
        using var request = new HttpRequestMessage(HttpMethod.Put, PatronUri(patronId))
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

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
            (400, IdNumberNotUnique) => UpdatePatronOutcome.IdNumberAlreadyRegistered,
            (404, NotFound) => UpdatePatronOutcome.NotFound,
            _ => throw KohaFailures.Status(logger, UpdatePatron, status, KohaErrorCodeLogFilter.Filter(errorCode)),
        };
    }

    private Uri PatronUri(PatronId patronId) => new(options.Value.ApiBaseAddress, $"patrons/{patronId}");

    /// <summary>Whether the property is present and is <c>null</c> or a string.</summary>
    private static bool TryTextOrNull(JsonElement properties, string name, out string? value)
    {
        value = null;
        if (!properties.TryGetProperty(name, out var element) || element.ValueKind is not (JsonValueKind.Null or JsonValueKind.String))
        {
            return false;
        }

        value = element.GetString();
        return true;
    }

    /// <summary>The <c>error_code</c> of an error answer, or <c>null</c> when it has none.</summary>
    private static string? ErrorCode(JsonDocument? answer) =>
        answer?.RootElement is { ValueKind: JsonValueKind.Object } root
            ? Text(root, "error_code")
            : null;

    private static string? Text(JsonElement json, string name) =>
        json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
