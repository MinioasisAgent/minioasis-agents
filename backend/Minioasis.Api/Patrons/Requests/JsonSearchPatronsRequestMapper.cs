using Minioasis.Api.Shared.Requests;
using Minioasis.Application.Patrons.Requests;
using System.Text.Json;

namespace Minioasis.Api.Patrons.Requests;

/// <summary>
/// Converts the body of <c>searchPatrons</c> into the request of the use case (brief 006, part 3; brief 016, part 3).
/// It decides nothing about the values: Application removes the white space, checks the length of the text, and checks
/// the range of the page number and the page size (CD-002).
/// </summary>
internal static class JsonSearchPatronsRequestMapper
{
    /// <summary>
    /// Reads the body. A content type that is not <c>application/json</c>, by the rule of <c>addPatron</c>, a body that is
    /// not a JSON object, a <c>text</c> that is missing or not a string, and a <c>page</c> or <c>pageSize</c> that is
    /// missing or not a whole number that fits in a 32-bit signed integer give
    /// <see cref="SearchPatronsRequest.Malformed"/>.
    /// A string that cannot be read as text, because it holds an unpaired surrogate escape or bytes that are not valid
    /// UTF-8, is not a string either. Other properties are ignored, as in the bodies of brief 003.
    /// </summary>
    public static async Task<SearchPatronsRequest> ReadAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!JsonRequestBody.IsJson(request.ContentType))
        {
            return SearchPatronsRequest.Malformed;
        }

        JsonDocument document;
        try
        {
            document = await JsonDocument.ParseAsync(request.Body, cancellationToken: cancellationToken);
        }
        catch (JsonException)
        {
            return SearchPatronsRequest.Malformed;
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return SearchPatronsRequest.Malformed;
            }

            var properties = JsonRequestBody.ReadableProperties(document.RootElement);
            if (!properties.TryGetValue("text", out var text)
                || text.ValueKind != JsonValueKind.String
                || WholeNumber(properties, "page") is not { } page
                || WholeNumber(properties, "pageSize") is not { } pageSize)
            {
                return SearchPatronsRequest.Malformed;
            }

            try
            {
                return new SearchPatronsRequest(text.GetString(), page, pageSize);
            }
            catch (InvalidOperationException)
            {
                return SearchPatronsRequest.Malformed;
            }
        }
    }

    private static int? WholeNumber(Dictionary<string, JsonElement> properties, string name) =>
        properties.TryGetValue(name, out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt32(out var number)
            ? number
            : null;
}
