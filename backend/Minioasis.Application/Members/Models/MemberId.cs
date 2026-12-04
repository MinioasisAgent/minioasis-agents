using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Minioasis.Application.Members.Models;

/// <summary>
/// A member's Koha number (Koha's <c>patron_id</c>): a whole number from 1 to 2147483647.
/// </summary>
public sealed record MemberId
{
    private MemberId(int value)
    {
        Value = value;
    }

    public int Value
    {
        get;
    }

    /// <summary>
    /// Accepts one or more ASCII digits without a leading zero, whose value fits in a 32-bit signed integer, by the
    /// rule of brief 001 for an item number. Whitespace, a sign, a decimal point, or any other character is refused.
    /// </summary>
    public static bool TryCreate(string? text, [NotNullWhen(true)] out MemberId? memberId)
    {
        memberId = IsDigitsWithoutLeadingZero(text)
            && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
                ? new MemberId(value)
                : null;
        return memberId is not null;
    }

    /// <summary>Accepts a positive number, such as one that Koha returned.</summary>
    public static bool TryCreate(int value, [NotNullWhen(true)] out MemberId? memberId)
    {
        memberId = value > 0 ? new MemberId(value) : null;
        return memberId is not null;
    }

    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);

    private static bool IsDigitsWithoutLeadingZero([NotNullWhen(true)] string? text) =>
        !string.IsNullOrEmpty(text) && text[0] != '0' && text.All(char.IsAsciiDigit);
}
