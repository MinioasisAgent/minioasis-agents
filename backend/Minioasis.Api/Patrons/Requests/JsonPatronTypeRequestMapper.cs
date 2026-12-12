using Minioasis.Api.Shared.Requests;
using Minioasis.Application.Patrons.Requests;
using System.Text.Json;

namespace Minioasis.Api.Patrons.Requests;

/// <summary>
/// Converts the bodies of <c>addPatronType</c> and <c>setPatronTypeLimits</c> into the requests of the use cases. It
/// decides nothing about a value: it passes on the name when it is a JSON string, each number as the text of the JSON
/// number exactly as the client wrote it, and null for anything else, and Application applies every rule in the order
/// of brief 004, part 3 (CD-002). A property that the contract does not name is ignored, and so is a property whose
/// name cannot be read as text, by brief 003's reading of the properties of a body.
/// </summary>
internal static class JsonPatronTypeRequestMapper
{
    public static async Task<AddPatronTypeRequest> ReadAddAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        using var document = await ReadObjectAsync(request, cancellationToken);
        if (document is null)
        {
            return AddPatronTypeRequest.Malformed;
        }

        var body = JsonRequestBody.ReadableProperties(document.RootElement);
        return new AddPatronTypeRequest(
            Text(body, "name"),
            Number(body, "bookLimit"),
            Number(body, "enrolmentFee"),
            Number(body, "membershipMonths"),
            Number(body, "loanDays"),
            Number(body, "renewals"),
            Number(body, "renewalDays"),
            Number(body, "finePerDay"),
            Number(body, "reservationsAllowed"),
            Number(body, "pickupDays"),
            Number(body, "deposit"));
    }

    public static async Task<SetPatronTypeLimitsRequest> ReadSetLimitsAsync(
        string id,
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        using var document = await ReadObjectAsync(request, cancellationToken);
        if (document is null)
        {
            return SetPatronTypeLimitsRequest.Malformed(id);
        }

        var body = JsonRequestBody.ReadableProperties(document.RootElement);
        return new SetPatronTypeLimitsRequest(
            id,
            Number(body, "bookLimit"),
            Number(body, "loanDays"),
            Number(body, "renewals"),
            Number(body, "renewalDays"),
            Number(body, "finePerDay"),
            Number(body, "reservationsAllowed"),
            Number(body, "pickupDays"));
    }

    /// <summary>
    /// The body as a JSON object, or <c>null</c> when the content type is not <c>application/json</c> or the body is
    /// not a JSON object (brief 004, part 3), by the same rule of the content type as <c>addPatron</c>.
    /// </summary>
    private static async Task<JsonDocument?> ReadObjectAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!JsonRequestBody.IsJson(request.ContentType))
        {
            return null;
        }

        JsonDocument document;
        try
        {
            document = await JsonDocument.ParseAsync(request.Body, cancellationToken: cancellationToken);
        }
        catch (JsonException)
        {
            return null;
        }

        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            document.Dispose();
            return null;
        }

        return document;
    }

    /// <summary>
    /// A property name is compared exactly. Anything but a JSON string is null, and so is a string that holds an
    /// unpaired surrogate escape such as <c>"\ud800"</c>, which is not text and which
    /// <see cref="JsonElement.GetString"/> refuses: Application then answers that the name is not valid.
    /// </summary>
    private static string? Text(IReadOnlyDictionary<string, JsonElement> body, string name)
    {
        if (!body.TryGetValue(name, out var value) || value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        try
        {
            return value.GetString();
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>A property name is compared exactly. Anything but a JSON number is null.</summary>
    private static string? Number(IReadOnlyDictionary<string, JsonElement> body, string name) =>
        body.TryGetValue(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetRawText() : null;
}
