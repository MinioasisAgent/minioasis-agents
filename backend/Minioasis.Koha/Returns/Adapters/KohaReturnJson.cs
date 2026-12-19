using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Returns.Models;
using System.Text.Json;

namespace Minioasis.Koha.Returns.Adapters;

/// <summary>
/// The reads of Koha's embedded patron that returning a book and listing the recent returns share (brief 008, part 3,
/// rule 5).
/// </summary>
internal static class KohaReturnJson
{
    /// <summary>
    /// A patron object with a positive <c>patron_id</c>, with its <c>cardnumber</c>, <c>firstname</c>, and
    /// <c>surname</c>; a part that is missing, empty, or not a string is <c>null</c>. Anything else, such as the
    /// <c>null</c> that Koha embeds once the patron is deleted, is no patron (<c>null</c>).
    /// </summary>
    public static ReturnPatron? ReadPatron(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var patron) || patron.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return patron.TryGetProperty("patron_id", out var id)
            && id.ValueKind == JsonValueKind.Number
            && id.TryGetInt32(out var number)
            && PatronId.TryCreate(number, out var patronId)
                ? new ReturnPatron(patronId, TextOrNull(patron, "cardnumber"), TextOrNull(patron, "firstname"), TextOrNull(patron, "surname"))
                : null;
    }

    /// <summary>The named object of a JSON object, or <c>null</c> when it is not an object.</summary>
    public static JsonElement? Object(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Object ? value : null;

    private static string? TextOrNull(JsonElement properties, string name) =>
        properties.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
        && value.GetString() is { Length: > 0 } text
            ? text
            : null;
}
