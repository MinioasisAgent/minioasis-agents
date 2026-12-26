using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Reservations.Models;
using System.Globalization;
using System.Text.Json;

namespace Minioasis.Koha.Reservations.Adapters;

/// <summary>
/// The reads of Koha's hold JSON that the reservation adapters share (brief 023, part 3). The fields are those of the
/// schema <c>hold</c> in <c>contracts/holds.openapi.json</c>.
/// </summary>
internal static class KohaHoldJson
{
    public const string EmbedHeader = "x-koha-embed";

    /// <summary>
    /// A hold object with a positive <c>hold_id</c> and <c>patron_id</c>, a <c>hold_date</c>, a whole-number
    /// <c>priority</c>, a <c>status</c> that is a string or <c>null</c>, and a <c>suspended</c> that is a boolean or is
    /// missing, which counts as not suspended. The title and the barcode come from the embedded <c>biblio</c> and
    /// <c>item</c> when Koha embeds them. Anything else is <c>null</c>, which the caller reports as an invalid response.
    /// </summary>
    public static StoredReservation? ReadHold(JsonElement hold)
    {
        if (hold.ValueKind != JsonValueKind.Object
            || ReadId(hold) is not { } id
            || PositiveNumber(hold, "patron_id") is not { } patronNumber
            || !PatronId.TryCreate(patronNumber, out var patronId)
            || Date(hold, "hold_date") is not { } reservedOn
            || !hold.TryGetProperty("priority", out var priority)
            || priority.ValueKind != JsonValueKind.Number
            || !priority.TryGetInt32(out var place)
            || (hold.TryGetProperty("status", out var status) && status.ValueKind is not (JsonValueKind.Null or JsonValueKind.String))
            || (hold.TryGetProperty("suspended", out var suspended) && suspended.ValueKind is not (JsonValueKind.True or JsonValueKind.False)))
        {
            return null;
        }

        return new StoredReservation(
            id,
            patronId,
            PositiveNumber(hold, "biblio_id"),
            Embedded(hold, "biblio") is { } biblio ? TextOrNull(biblio, "title") : null,
            reservedOn,
            status.ValueKind == JsonValueKind.String ? status.GetString() : null,
            place,
            PositiveNumber(hold, "item_id"),
            Embedded(hold, "item") is { } item ? TextOrNull(item, "external_id") : null,
            Date(hold, "expiration_date"),
            suspended.ValueKind == JsonValueKind.True);
    }

    /// <summary>A JSON array of holds that <see cref="ReadHold"/> can read; anything else is <c>null</c>.</summary>
    public static List<StoredReservation>? ReadHolds(JsonDocument? answer)
    {
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } holds)
        {
            return null;
        }

        var reservations = new List<StoredReservation>();
        foreach (var hold in holds.EnumerateArray())
        {
            if (ReadHold(hold) is not { } reservation)
            {
                return null;
            }

            reservations.Add(reservation);
        }

        return reservations;
    }

    /// <summary>The hold's positive <c>hold_id</c>, or <c>null</c>.</summary>
    public static ReservationId? ReadId(JsonElement properties) =>
        PositiveNumber(properties, "hold_id") is { } number && ReservationId.TryCreate(number, out var id) ? id : null;

    /// <summary>The named calendar date, written by Koha as <c>yyyy-MM-dd</c>, or <c>null</c>.</summary>
    public static DateOnly? Date(JsonElement properties, string name) =>
        properties.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
        && DateOnly.TryParseExact(value.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;

    /// <summary>The named embedded object, or <c>null</c> when Koha embeds none.</summary>
    public static JsonElement? Embedded(JsonElement properties, string name) =>
        properties.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Object ? value : null;

    /// <summary>The named positive whole number, or <c>null</c> when it is missing, <c>null</c>, or anything else.</summary>
    public static int? PositiveNumber(JsonElement properties, string name) =>
        properties.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt32(out var number)
        && number > 0
            ? number
            : null;

    /// <summary>The named string, or <c>null</c> when it is missing, empty, or not a string.</summary>
    public static string? TextOrNull(JsonElement properties, string name) =>
        properties.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
        && value.GetString() is { Length: > 0 } text
            ? text
            : null;
}
