using Minioasis.Application.Members.Models;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;

namespace Minioasis.Koha.Members.Mappers;

/// <summary>
/// Reads the answer of <c>GET /circulation_rules?effective=false</c> into the limits of each member type, as brief
/// 004, part 3, "How the rules are read for the list", says.
/// </summary>
/// <remarks>
/// The entries are read by hand, not through the generated type, which sets <c>context</c> to an empty object when
/// Koha sends none, so that an entry without a <c>context</c> object could not be told apart (brief 004, part 7).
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
    /// Reads the limits of every member type that has an entry for all libraries and all item types, keyed by its
    /// code, compared with regard to letter case. Every other entry is ignored, also Koha's default rule. Returns
    /// false, for an invalid response, when the body is not a JSON array, or when an entry is not a JSON object or has
    /// no <c>context</c> object.
    /// </summary>
    public static bool TryMap(
        byte[] json,
        [NotNullWhen(true)] out IReadOnlyDictionary<string, StoredMemberTypeLimits>? limitsByCode)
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

            var limits = new Dictionary<string, StoredMemberTypeLimits>(StringComparer.Ordinal);
            foreach (var entry in document.RootElement.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object
                    || !entry.TryGetProperty("context", out var context)
                    || context.ValueKind != JsonValueKind.Object)
                {
                    return false;
                }

                if (MemberTypeCode(context) is { } code)
                {
                    limits.TryAdd(code, ReadLimits(entry));
                }
            }

            limitsByCode = limits;
            return true;
        }
    }

    /// <summary>
    /// The code of the member type whose rules for all libraries and all item types the context names, or null for
    /// any other context, also that of Koha's default rule.
    /// </summary>
    private static string? MemberTypeCode(JsonElement context)
    {
        var code = StringProperty(context, "patron_category_id");
        return code is not null and not All
            && StringProperty(context, "library_id") == All
            && StringProperty(context, "item_type_id") == All
                ? code
                : null;
    }

    /// <summary>
    /// The loan days, the renewal days, and the fine are counted in days only when <c>lengthunit</c> is <c>days</c>,
    /// and the fine is per day only when <c>chargeperiod</c> is 1 (brief 004, part 3).
    /// </summary>
    private static StoredMemberTypeLimits ReadLimits(JsonElement entry)
    {
        var inDays = StringProperty(entry, "lengthunit") == "days";
        var chargedEachDay = IsOne(entry, "chargeperiod");

        return new StoredMemberTypeLimits(
            BookLimit: WholeNumber(entry, "maxissueqty"),
            LoanDays: inDays ? WholeNumber(entry, "issuelength") : null,
            Renewals: WholeNumber(entry, "renewalsallowed"),
            RenewalDays: inDays ? WholeNumber(entry, "renewalperiod") : null,
            FinePerDay: inDays && chargedEachDay ? Fine(entry) : null);
    }

    /// <summary>A string of 1 to 9 ASCII digits, or a JSON number without a fraction from 0 to 999999999.</summary>
    private static int? WholeNumber(JsonElement entry, string rule)
    {
        if (!entry.TryGetProperty(rule, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.String)
        {
            var text = value.GetString()!;
            return text.Length is >= 1 and <= 9 && text.All(char.IsAsciiDigit)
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
    private static decimal? Fine(JsonElement entry)
    {
        if (!entry.TryGetProperty("fine", out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.String)
        {
            var text = value.GetString()!;
            return text.Length <= MaximumFineLength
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
    private static bool IsOne(JsonElement entry, string rule)
    {
        if (!entry.TryGetProperty(rule, out var value))
        {
            return false;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() == "1",
            JsonValueKind.Number => value.TryGetDecimal(out var number) && number == 1,
            _ => false,
        };
    }

    private static string? StringProperty(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    /// <summary>Removes the trailing zeros that Koha's database adds, so that <c>0.500000</c> is 0.5.</summary>
    private static decimal Normalize(decimal value) => value / 1.0000000000000000000000000000m;
}
