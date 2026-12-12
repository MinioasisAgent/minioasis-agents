using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Reservations.Models;
using Minioasis.Koha.Shared.Json;
using System.Globalization;
using System.Text.Json;

namespace Minioasis.Koha.Reservations.Adapters;

/// <summary>
/// The reads of Koha's hold JSON that the reservation adapters share (brief 023, part 3). The fields are those of the
/// schema <c>hold</c> in <c>contracts/holds.openapi.json</c>. Every read goes through <see cref="ReadableJson"/>, so no
/// read throws.
/// </summary>
internal static class KohaHoldJson
{
    public const string EmbedHeader = "x-koha-embed";

    /// <summary>
    /// A hold object with a positive <c>hold_id</c> and <c>patron_id</c>, a <c>hold_date</c>, a whole-number
    /// <c>priority</c>, and a <c>status</c> that is a string or <c>null</c>. The title and the barcode come from the
    /// embedded <c>biblio</c> and <c>item</c> when Koha embeds them. Anything else is <c>null</c>, which the caller
    /// reports as an invalid response.
    /// </summary>
    public static StoredReservation? ReadHold(JsonElement hold)
    {
        if (hold.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var properties = ReadableJson.Properties(hold);
        if (ReadId(properties) is not { } id
            || PositiveNumber(properties, "patron_id") is not { } patronNumber
            || !PatronId.TryCreate(patronNumber, out var patronId)
            || Date(properties, "hold_date") is not { } reservedOn
            || !properties.TryGetValue("priority", out var priority)
            || priority.ValueKind != JsonValueKind.Number
            || !priority.TryGetInt32(out var place)
            || !TryReadStatus(properties, out var status))
        {
            return null;
        }

        return new StoredReservation(
            id,
            patronId,
            PositiveNumber(properties, "biblio_id"),
            Embedded(properties, "biblio") is { } biblio ? TextOrNull(biblio, "title") : null,
            reservedOn,
            status,
            place,
            PositiveNumber(properties, "item_id"),
            Embedded(properties, "item") is { } item ? TextOrNull(item, "external_id") : null,
            Date(properties, "expiration_date"));
    }

    /// <summary>The hold's positive <c>hold_id</c>, or <c>null</c>.</summary>
    public static ReservationId? ReadId(IReadOnlyDictionary<string, JsonElement> properties) =>
        PositiveNumber(properties, "hold_id") is { } number && ReservationId.TryCreate(number, out var id) ? id : null;

    /// <summary>The named calendar date, written by Koha as <c>yyyy-MM-dd</c>, or <c>null</c>.</summary>
    public static DateOnly? Date(IReadOnlyDictionary<string, JsonElement> properties, string name) =>
        ReadableJson.Text(properties, name) is { } text
        && DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;

    /// <summary>The named embedded object as its readable properties, or <c>null</c> when Koha embeds none.</summary>
    public static IReadOnlyDictionary<string, JsonElement>? Embedded(IReadOnlyDictionary<string, JsonElement> properties, string name) =>
        properties.TryGetValue(name, out var value) && value.ValueKind == JsonValueKind.Object ? ReadableJson.Properties(value) : null;

    /// <summary>The named positive whole number, or <c>null</c> when it is missing, <c>null</c>, or anything else.</summary>
    public static int? PositiveNumber(IReadOnlyDictionary<string, JsonElement> properties, string name) =>
        properties.TryGetValue(name, out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt32(out var number)
        && number > 0
            ? number
            : null;

    /// <summary>The named string, or <c>null</c> when it is missing, empty, or not a string.</summary>
    public static string? TextOrNull(IReadOnlyDictionary<string, JsonElement> properties, string name) =>
        ReadableJson.Text(properties, name) is { Length: > 0 } text ? text : null;

    /// <summary>The <c>status</c> is <c>null</c>, missing, or a string. Any other value cannot be read.</summary>
    private static bool TryReadStatus(IReadOnlyDictionary<string, JsonElement> properties, out string? status)
    {
        status = null;
        if (!properties.TryGetValue("status", out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        status = ReadableJson.Text(value);
        return status is not null;
    }
}
