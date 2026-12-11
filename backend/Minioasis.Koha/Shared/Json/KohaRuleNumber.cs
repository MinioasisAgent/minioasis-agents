using System.Globalization;
using System.Text.Json;

namespace Minioasis.Koha.Shared.Json;

/// <summary>
/// The test of brief 004, part 3, for a usable whole-number value of a Koha circulation rule, which the patron types
/// (brief 004) and the renewals of a patron's loans (brief 021, rule 10) share.
/// </summary>
internal static class KohaRuleNumber
{
    /// <summary>The largest whole-number rule value that is usable: nine digits.</summary>
    private const decimal MaximumWholeNumber = 999_999_999m;

    /// <summary>
    /// A string of 1 to 9 ASCII digits, or a JSON number without a fraction from 0 to 999999999. Every other value,
    /// such as <c>null</c>, <c>""</c>, or <c>abc</c>, is not usable and gives <c>null</c>.
    /// </summary>
    public static int? WholeNumber(JsonElement value)
    {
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
}
