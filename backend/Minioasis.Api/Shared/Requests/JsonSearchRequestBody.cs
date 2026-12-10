using System.Text.Json;

namespace Minioasis.Api.Shared.Requests;

/// <summary>
/// Reads the body of a search for one page, which <c>searchPatrons</c> and <c>searchTitles</c> share: a JSON object
/// with <c>text</c>, <c>page</c>, and <c>pageSize</c> (brief 016, part 3; brief 010, part 3). It decides nothing about
/// the values: Application removes the white space, checks the length of the text, and checks the range of the page
/// number and the page size (CD-002).
/// </summary>
internal static class JsonSearchRequestBody
{
    /// <summary>
    /// Reads the body. A content type that is not <c>application/json</c>, by the rule of <c>addPatron</c>, a body that is
    /// not a JSON object, a <c>text</c> that is missing or not a string, and a <c>page</c> or <c>pageSize</c> that is
    /// missing or not a whole number that fits in a 32-bit signed integer give <c>null</c>. A string that cannot be read
    /// as text, because it holds an unpaired surrogate escape or bytes that are not valid UTF-8, is not a string either.
    /// Other properties are ignored, as in the bodies of brief 003.
    /// </summary>
    public static async Task<(string Text, int Page, int PageSize)?> ReadAsync(HttpRequest request, CancellationToken cancellationToken)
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

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var properties = JsonRequestBody.ReadableProperties(document.RootElement);
            if (!properties.TryGetValue("text", out var text)
                || text.ValueKind != JsonValueKind.String
                || WholeNumber(properties, "page") is not { } page
                || WholeNumber(properties, "pageSize") is not { } pageSize)
            {
                return null;
            }

            try
            {
                return (text.GetString()!, page, pageSize);
            }
            catch (InvalidOperationException)
            {
                return null;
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
