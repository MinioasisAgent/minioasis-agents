using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Minioasis.Application.Fines.Models;

/// <summary>
/// Koha's account line number of a charge: a whole number from 1 to 2147483647.
/// </summary>
public sealed record ChargeId
{
    private ChargeId(int value)
    {
        Value = value;
    }

    public int Value
    {
        get;
    }

    /// <summary>
    /// Accepts one or more ASCII digits without a leading zero, whose value fits in a 32-bit signed integer, by the
    /// rule of brief 001, part 3. Whitespace, a sign, a decimal point, or any other character is refused.
    /// </summary>
    public static bool TryCreate(string? text, [NotNullWhen(true)] out ChargeId? chargeId)
    {
        chargeId = !string.IsNullOrEmpty(text)
            && text[0] != '0'
            && text.All(char.IsAsciiDigit)
            && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
                ? new ChargeId(value)
                : null;
        return chargeId is not null;
    }

    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
