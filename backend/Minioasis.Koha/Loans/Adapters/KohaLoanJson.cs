using Minioasis.Application.Items.Models;
using Minioasis.Koha.Shared.Json;
using System.Globalization;
using System.Text.Json;

namespace Minioasis.Koha.Loans.Adapters;

/// <summary>
/// The reads of Koha's item and checkout JSON that checking out a book and listing a patron's loans share (brief 007,
/// part 3). Every read goes through <see cref="ReadableJson"/>, so no read throws.
/// </summary>
internal static class KohaLoanJson
{
    public const string EmbedHeader = "x-koha-embed";

    /// <summary>
    /// The date-time formats that Koha writes, RFC 3339 with seconds and an offset from UTC, such as
    /// <c>2026-12-09T00:21:46+08:00</c> (test Koha, 26.11). A date-time without an offset is not accepted, because its
    /// time zone would be unknown.
    /// </summary>
    private static readonly string[] DateTimeFormats = ["yyyy-MM-dd'T'HH:mm:sszzz", "yyyy-MM-dd'T'HH:mm:ss'Z'"];

    /// <summary>
    /// An item with a positive <c>item_id</c>. The barcode is its <c>external_id</c>; the title and the number of the
    /// title come from the embedded <c>biblio</c>, and are <c>null</c> when Koha embeds none. A barcode or a title that
    /// is missing, empty, or not a string is <c>null</c>. Anything that is not such an item is <c>null</c>.
    /// </summary>
    public static KohaLoanItem? ReadItem(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var properties = ReadableJson.Properties(item);
        if (PositiveNumber(properties, "item_id") is not { } number || !ItemId.TryCreate(number, out var itemId))
        {
            return null;
        }

        var biblio = properties.TryGetValue("biblio", out var embedded) && embedded.ValueKind == JsonValueKind.Object
            ? ReadableJson.Properties(embedded)
            : null;
        return new KohaLoanItem(
            itemId,
            biblio is null ? null : PositiveNumber(biblio, "biblio_id"),
            TextOrNull(properties, "external_id"),
            biblio is null ? null : TextOrNull(biblio, "title"));
    }

    /// <summary>
    /// The named date-time of a JSON object, at the offset that Koha wrote, or <c>null</c> when it is missing or not
    /// in one of Koha's formats.
    /// </summary>
    public static DateTimeOffset? DateTime(IReadOnlyDictionary<string, JsonElement> properties, string name) =>
        ReadableJson.Text(properties, name) is { } text
        && DateTimeOffset.TryParseExact(text, DateTimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var value)
            ? value
            : null;

    /// <summary>Whether a 404 answer's <c>error_code</c> is <c>not_found</c>.</summary>
    public static bool IsNotFound(JsonDocument? error) =>
        error?.RootElement is { ValueKind: JsonValueKind.Object } root
        && ReadableJson.Text(ReadableJson.Properties(root), "error_code") == "not_found";

    private static int? PositiveNumber(IReadOnlyDictionary<string, JsonElement> properties, string name) =>
        properties.TryGetValue(name, out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt32(out var number)
        && number > 0
            ? number
            : null;

    private static string? TextOrNull(IReadOnlyDictionary<string, JsonElement> properties, string name) =>
        ReadableJson.Text(properties, name) is { Length: > 0 } text ? text : null;
}
