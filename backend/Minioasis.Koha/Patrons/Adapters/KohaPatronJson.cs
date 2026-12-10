using System.Text.Json;

namespace Minioasis.Koha.Patrons.Adapters;

/// <summary>
/// The reads of Koha's patron JSON that <c>getPatron</c> and <c>listPatrons</c> share (brief 003, part 3; brief 006,
/// part 3).
/// </summary>
internal static class KohaPatronJson
{
    public const string EmbedHeader = "x-koha-embed";
    public const string ExtendedAttributes = "extended_attributes";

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
