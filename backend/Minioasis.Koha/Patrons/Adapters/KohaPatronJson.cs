using Minioasis.Application.Patrons.Models;
using System.Globalization;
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

    /// <summary>
    /// The termination of the first extended attribute of the type <c>TERMINATED</c>, or <c>null</c> when there is none
    /// (brief 030, rule 2). A value that <see cref="KohaTerminatedValue"/> cannot read still terminates the patron.
    /// </summary>
    public static PatronTermination? Termination(JsonElement patron)
    {
        foreach (var attribute in Attributes(patron, KohaPatronAttributeTypes.Terminated))
        {
            return KohaTerminatedValue.TryParse(Text(attribute, "value"), out var on, out var reason)
                ? new PatronTermination(on, reason)
                : new PatronTermination(null, null);
        }

        return null;
    }

    /// <summary>
    /// Each extended attribute of the type <c>DEFERRED</c> with a positive <c>extended_attribute_id</c> and a value
    /// that is a positive charge number (brief 030, rule 5). Any other such attribute is ignored.
    /// </summary>
    public static IReadOnlyList<PatronDeferral> Deferrals(JsonElement patron)
    {
        var deferrals = new List<PatronDeferral>();
        foreach (var attribute in Attributes(patron, KohaPatronAttributeTypes.Deferred))
        {
            if (attribute.TryGetProperty("extended_attribute_id", out var id)
                && id.ValueKind == JsonValueKind.Number
                && id.TryGetInt32(out var attributeId)
                && attributeId > 0
                && int.TryParse(Text(attribute, "value"), NumberStyles.None, CultureInfo.InvariantCulture, out var chargeId)
                && chargeId > 0)
            {
                deferrals.Add(new PatronDeferral(attributeId, chargeId));
            }
        }

        return deferrals;
    }

    /// <summary>Whether the patron has an extended attribute of the type <c>TERMINATED</c>.</summary>
    public static bool IsTerminated(JsonElement patron) => Attributes(patron, KohaPatronAttributeTypes.Terminated).Any();

    private static IEnumerable<JsonElement> Attributes(JsonElement patron, string type)
    {
        if (!patron.TryGetProperty(ExtendedAttributes, out var attributes) || attributes.ValueKind != JsonValueKind.Array)
        {
            yield break;
        }

        foreach (var attribute in attributes.EnumerateArray())
        {
            if (attribute.ValueKind == JsonValueKind.Object && Text(attribute, "type") == type)
            {
                yield return attribute;
            }
        }
    }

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
