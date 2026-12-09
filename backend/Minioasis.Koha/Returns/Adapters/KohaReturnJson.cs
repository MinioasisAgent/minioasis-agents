using Minioasis.Application.Members.Models;
using Minioasis.Application.Returns.Models;
using Minioasis.Koha.Shared.Json;
using System.Text.Json;

namespace Minioasis.Koha.Returns.Adapters;

/// <summary>
/// The reads of Koha's embedded patron that returning a book and listing the recent returns share (brief 008, part 3,
/// rule 5). Every read goes through <see cref="ReadableJson"/>, so no read throws.
/// </summary>
internal static class KohaReturnJson
{
    /// <summary>
    /// A patron object with a positive <c>patron_id</c>, with its <c>cardnumber</c>, <c>firstname</c>, and
    /// <c>surname</c>; a part that is missing, empty, or not a string is <c>null</c>. Anything else, such as the
    /// <c>null</c> that Koha embeds once the patron is deleted, is no patron (<c>null</c>).
    /// </summary>
    public static ReturnPatron? ReadPatron(IReadOnlyDictionary<string, JsonElement> parent, string name)
    {
        if (!parent.TryGetValue(name, out var patron) || patron.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var properties = ReadableJson.Properties(patron);
        return properties.TryGetValue("patron_id", out var id)
            && id.ValueKind == JsonValueKind.Number
            && id.TryGetInt32(out var number)
            && MemberId.TryCreate(number, out var memberId)
                ? new ReturnPatron(memberId, TextOrNull(properties, "cardnumber"), TextOrNull(properties, "firstname"), TextOrNull(properties, "surname"))
                : null;
    }

    /// <summary>The named object of a JSON object, as its readable properties, or <c>null</c> when it is not an object.</summary>
    public static IReadOnlyDictionary<string, JsonElement>? Object(IReadOnlyDictionary<string, JsonElement> parent, string name) =>
        parent.TryGetValue(name, out var value) && value.ValueKind == JsonValueKind.Object ? ReadableJson.Properties(value) : null;

    private static string? TextOrNull(IReadOnlyDictionary<string, JsonElement> properties, string name) =>
        ReadableJson.Text(properties, name) is { Length: > 0 } text ? text : null;
}
