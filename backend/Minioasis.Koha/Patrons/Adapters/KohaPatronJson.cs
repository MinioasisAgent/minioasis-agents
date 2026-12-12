using Minioasis.Application.Patrons.Models;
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

    /// <summary>The patron's gender: Koha's <c>M</c> is male, <c>F</c> is female, and every other value is <c>null</c>.</summary>
    public static PatronGender? Gender(JsonElement patron) => Text(patron, "gender") switch
    {
        "M" => PatronGender.Male,
        "F" => PatronGender.Female,
        _ => null,
    };

    /// <summary>The value of the first extended attribute of the type <c>IC</c>, or <c>null</c>.</summary>
    public static string? Ic(JsonElement patron) => AttributeValue(patron, KohaPatronAttributeTypes.Ic);

    /// <summary>
    /// The booked patron type of the first extended attribute of the type <c>NEXT_TYPE</c>, or <c>null</c> when there is
    /// none or its value cannot be read (brief 029, rule 9).
    /// </summary>
    public static (string PatronTypeId, DateOnly From)? NextType(JsonElement patron) =>
        KohaNextTypeValue.TryParse(AttributeValue(patron, KohaPatronAttributeTypes.NextType), out var patronTypeId, out var from)
            ? (patronTypeId, from)
            : null;

    private static string? AttributeValue(JsonElement patron, string type)
    {
        if (!patron.TryGetProperty(ExtendedAttributes, out var attributes) || attributes.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var attribute in attributes.EnumerateArray())
        {
            if (attribute.ValueKind == JsonValueKind.Object && Text(attribute, "type") == type)
            {
                return Text(attribute, "value");
            }
        }

        return null;
    }
}
