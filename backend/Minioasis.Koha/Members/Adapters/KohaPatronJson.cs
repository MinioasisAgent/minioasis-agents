using System.Text.Json;

namespace Minioasis.Koha.Members.Adapters;

/// <summary>
/// The reads of Koha's patron JSON that <c>getPatron</c> and <c>listPatrons</c> share (brief 003, part 3; brief 006,
/// part 3).
/// </summary>
internal static class KohaPatronJson
{
    public const string EmbedHeader = "x-koha-embed";
    public const string ExtendedAttributes = "extended_attributes";

    /// <summary>
    /// The body as JSON, or <c>null</c> when it is not JSON. The deadline handler has already buffered it. The bytes
    /// are parsed as they are, and not decoded to text first, so that bytes which are not valid UTF-8 make the read of
    /// that string fail instead of turning into replacement characters that staff would see as the member's data.
    /// </summary>
    public static async Task<JsonDocument?> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        try
        {
            return await JsonDocument.ParseAsync(body, cancellationToken: cancellationToken);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// The value of the property when it is a string that is not empty, otherwise <c>null</c>. A string that cannot
    /// be read throws <see cref="InvalidOperationException"/>, which the caller turns into an invalid response.
    /// </summary>
    public static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
        && value.GetString() is { Length: > 0 } text
            ? text
            : null;

    /// <summary>The value of the first extended attribute of the type <c>IC</c>, or <c>null</c>.</summary>
    public static string? Ic(JsonElement patron)
    {
        if (!patron.TryGetProperty(ExtendedAttributes, out var attributes) || attributes.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var attribute in attributes.EnumerateArray())
        {
            if (attribute.ValueKind == JsonValueKind.Object && Text(attribute, "type") == KohaPatronAttributeTypes.Ic)
            {
                return Text(attribute, "value");
            }
        }

        return null;
    }
}
