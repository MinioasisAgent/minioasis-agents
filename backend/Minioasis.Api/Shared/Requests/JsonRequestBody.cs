using System.Net.Http.Headers;
using System.Text.Json;

namespace Minioasis.Api.Shared.Requests;

/// <summary>
/// The rules that every JSON request body of the API shares: the content type, and how the properties are read
/// (brief 003, part 3; briefs 004, 006, and 007 use the same rules).
/// </summary>
internal static class JsonRequestBody
{
    private const string JsonMediaType = "application/json";

    /// <summary>
    /// The media type, compared without regard to letter case; a parameter such as a charset is allowed.
    /// </summary>
    public static bool IsJson(string? contentType) =>
        MediaTypeHeaderValue.TryParse(contentType, out var mediaType)
        && string.Equals(mediaType.MediaType, JsonMediaType, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The properties of the body by name, compared exactly. When a name occurs more than once, the last one counts,
    /// as with System.Text.Json's deserializer. A name that cannot be read as text, because it holds an unpaired
    /// surrogate escape such as <c>"\ud800"</c>, is none of the contract's names, so that property is ignored like any
    /// other property that the contract does not name.
    /// </summary>
    public static Dictionary<string, JsonElement> ReadableProperties(JsonElement body)
    {
        var properties = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in body.EnumerateObject())
        {
            string name;
            try
            {
                name = property.Name;
            }
            catch (InvalidOperationException)
            {
                continue;
            }

            properties[name] = property.Value;
        }

        return properties;
    }
}
