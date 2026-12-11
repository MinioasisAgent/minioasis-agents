using Minioasis.Koha.Shared.Json;
using System.Text.Json;

namespace Minioasis.Koha.Fines.Adapters;

/// <summary>
/// The reads of Koha's account JSON that the fines adapters share. Every read goes through
/// <see cref="ReadableJson"/>, so no read throws.
/// </summary>
internal static class KohaAccountJson
{
    /// <summary>The named JSON number as a decimal, or <c>null</c> when it is missing, not a number, or too large.</summary>
    public static decimal? Amount(IReadOnlyDictionary<string, JsonElement> properties, string name) =>
        properties.TryGetValue(name, out var value)
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetDecimal(out var amount)
                ? amount
                : null;

    /// <summary>The named positive whole number, or <c>null</c> when it is missing, <c>null</c>, or anything else.</summary>
    public static int? PositiveNumber(IReadOnlyDictionary<string, JsonElement> properties, string name) =>
        properties.TryGetValue(name, out var value)
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt32(out var number)
            && number > 0
                ? number
                : null;

    /// <summary>The properties of the answer when it is a JSON object, otherwise <c>null</c>.</summary>
    public static IReadOnlyDictionary<string, JsonElement>? Object(JsonElement? element) =>
        element is { ValueKind: JsonValueKind.Object } value ? ReadableJson.Properties(value) : null;
}
