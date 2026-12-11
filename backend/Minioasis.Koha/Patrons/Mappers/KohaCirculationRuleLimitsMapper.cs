using Minioasis.Application.Patrons.Models;
using Minioasis.Koha.Patrons.Adapters;
using Minioasis.Koha.Shared.Json;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;

namespace Minioasis.Koha.Patrons.Mappers;

/// <summary>
/// Reads the answer of <c>GET /circulation_rules?effective=false</c> into the limits of each patron type, as brief
/// 004, part 3, "How the rules are read for the list", says.
/// </summary>
/// <remarks>
/// The entries are read by hand, not through the generated type, which sets <c>context</c> to an empty object when
/// Koha sends none, so that an entry without a <c>context</c> object could not be told apart (brief 004, part 7).
/// Every name and string is read through <see cref="ReadableJson"/>, so that one that cannot be read as text throws
/// no exception: a context value that cannot be read is neither the code of a patron type nor a star, so the entry is
/// ignored; a rule value that cannot be read is not usable, so its limit is <c>null</c>; and a property whose name
/// cannot be read is an unknown property.
/// </remarks>
internal static class KohaCirculationRuleLimitsMapper
{
    /// <summary>The value of <c>library_id</c> and <c>item_type_id</c> in a rule for all libraries and all item types.</summary>
    private const string All = "*";

    /// <summary>The longest fine string that is usable.</summary>
    private const int MaximumFineLength = 12;

    /// <summary>The largest whole-number rule value that is usable: nine digits.</summary>
    private const decimal MaximumWholeNumber = 999_999_999m;

    /// <summary>
    /// Reads the limits of every patron type that has an entry for all libraries and all item types, keyed by its
    /// code, compared with regard to letter case. Every other entry is ignored, also Koha's default rule. Returns
    /// false, for an invalid response, when the body is not a JSON array, or when an entry is not a JSON object or has
    /// no <c>context</c> object.
    /// </summary>
    public static bool TryMap(
        byte[] json,
        [NotNullWhen(true)] out IReadOnlyDictionary<string, StoredPatronTypeLimits>? limitsByCode)
    {
        ArgumentNullException.ThrowIfNull(json);

        limitsByCode = null;
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return false;
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            var limits = new Dictionary<string, StoredPatronTypeLimits>(StringComparer.Ordinal);
            foreach (var element in document.RootElement.EnumerateArray())
            {
                if (element.ValueKind != JsonValueKind.Object)
                {
                    return false;
                }

                var entry = ReadableJson.Properties(element);
                if (!entry.TryGetValue("context", out var context) || context.ValueKind != JsonValueKind.Object)
                {
                    return false;
                }

                if (PatronTypeCode(ReadableJson.Properties(context)) is { } code)
                {
                    limits.TryAdd(code, ReadLimits(entry));
                }
            }

            limitsByCode = limits;
            return true;
        }
    }

    /// <summary>
    /// The code of the patron type whose rules for all libraries and all item types the context names, or null for
    /// any other context, also that of Koha's default rule.
    /// </summary>
    private static string? PatronTypeCode(IReadOnlyDictionary<string, JsonElement> context)
    {
        var code = ReadableJson.Text(context, "patron_category_id");
        return code is not null and not All
            && ReadableJson.Text(context, "library_id") == All
            && ReadableJson.Text(context, "item_type_id") == All
                ? code
                : null;
    }

    /// <summary>
    /// The loan days, the renewal days, and the fine are counted in days only when <c>lengthunit</c> is <c>days</c>,
    /// and the fine is per day only when <c>chargeperiod</c> is 1 (brief 004, part 3). The reservations and the pickup
    /// days are whole numbers that depend on no other rule: Koha counts the pickup days in days whatever
    /// <c>lengthunit</c> holds (brief 023, part 3).
    /// </summary>
    private static StoredPatronTypeLimits ReadLimits(IReadOnlyDictionary<string, JsonElement> entry)
    {
        var inDays = ReadableJson.Text(entry, "lengthunit") == "days";
        var chargedEachDay = IsOne(entry, "chargeperiod");

        return new StoredPatronTypeLimits(
            BookLimit: WholeNumber(entry, "maxissueqty"),
            LoanDays: inDays ? WholeNumber(entry, "issuelength") : null,
            Renewals: WholeNumber(entry, "renewalsallowed"),
            RenewalDays: inDays ? WholeNumber(entry, "renewalperiod") : null,
            FinePerDay: inDays && chargedEachDay ? Fine(entry) : null,
            ReservationsAllowed: WholeNumber(entry, "reservesallowed"),
            PickupDays: WholeNumber(entry, "holds_pickup_period"));
    }

    /// <summary>A string of 1 to 9 ASCII digits, or a JSON number without a fraction from 0 to 999999999.</summary>
    private static int? WholeNumber(IReadOnlyDictionary<string, JsonElement> entry, string rule)
    {
        if (!entry.TryGetValue(rule, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.String)
        {
            return ReadableJson.Text(value) is { Length: >= 1 and <= 9 } text && text.All(char.IsAsciiDigit)
                ? int.Parse(text, NumberStyles.None, CultureInfo.InvariantCulture)
                : null;
        }

        return value.ValueKind == JsonValueKind.Number
            && value.TryGetDecimal(out var number)
            && number == decimal.Truncate(number)
            && number is >= 0 and <= MaximumWholeNumber
                ? (int)number
                : null;
    }

    /// <summary>
    /// A string of at most 12 characters of ASCII digits with at most one <c>.</c> and at least one digit, or a JSON
    /// number of 0 or more.
    /// </summary>
    private static decimal? Fine(IReadOnlyDictionary<string, JsonElement> entry)
    {
        if (!entry.TryGetValue("fine", out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.String)
        {
            return ReadableJson.Text(value) is { Length: <= MaximumFineLength } text
                && text.All(character => char.IsAsciiDigit(character) || character == '.')
                && text.Count(character => character == '.') <= 1
                && text.Any(char.IsAsciiDigit)
                    ? Normalize(decimal.Parse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture))
                    : null;
        }

        return value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number) && number >= 0
            ? Normalize(number)
            : null;
    }

    /// <summary>True when the rule is the string <c>1</c> or a JSON number whose value is 1.</summary>
    private static bool IsOne(IReadOnlyDictionary<string, JsonElement> entry, string rule)
    {
        if (!entry.TryGetValue(rule, out var value))
        {
            return false;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => ReadableJson.Text(value) == "1",
            JsonValueKind.Number => value.TryGetDecimal(out var number) && number == 1,
            _ => false,
        };
    }

    /// <summary>Removes the trailing zeros that Koha's database adds, so that <c>0.500000</c> is 0.5.</summary>
    private static decimal Normalize(decimal value) => value / 1.0000000000000000000000000000m;
}
