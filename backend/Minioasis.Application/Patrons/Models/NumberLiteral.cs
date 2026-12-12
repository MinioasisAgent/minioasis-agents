using System.Globalization;
using System.Numerics;

namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// Reads the text of a JSON number by its exact decimal value, not by how it is written, so that <c>3</c>,
/// <c>3.0</c>, and <c>3e0</c> are the same whole number and <c>1.005</c> is not a whole multiple of 0.01
/// (brief 004, part 3). Text that is not a JSON number by RFC 8259, section 6, is refused.
/// </summary>
internal static class NumberLiteral
{
    /// <summary>
    /// More significant digits than this cannot belong to a value that a patron type accepts, so the text is refused
    /// before any arithmetic, however long it is.
    /// </summary>
    private const int MaximumSignificantDigits = 30;

    /// <summary>An exponent with more digits than this is refused, unless the number is 0.</summary>
    private const int MaximumExponentDigits = 9;

    /// <summary>Accepts a number whose value has no fraction and lies from <paramref name="minimum"/> to <paramref name="maximum"/>.</summary>
    public static bool TryReadWholeNumber(string? text, int minimum, int maximum, out int value)
    {
        value = 0;
        if (!TryParse(text, out var significand, out var exponent) || exponent < 0 || exponent > 10)
        {
            return false;
        }

        var exact = significand * BigInteger.Pow(10, exponent);
        if (exact < minimum || exact > maximum)
        {
            return false;
        }

        value = (int)exact;
        return true;
    }

    /// <summary>
    /// Accepts a number whose value is a whole multiple of 0.01 and lies from <paramref name="minimum"/> to
    /// <paramref name="maximum"/>.
    /// </summary>
    public static bool TryReadAmount(string? text, decimal minimum, decimal maximum, out decimal value)
    {
        value = 0;
        if (!TryParse(text, out var significand, out var exponent) || exponent < -2 || exponent > 20)
        {
            return false;
        }

        var cents = significand * BigInteger.Pow(10, exponent + 2);
        if (cents < new BigInteger(minimum * 100) || cents > new BigInteger(maximum * 100))
        {
            return false;
        }

        value = (decimal)cents / 100m;
        return true;
    }

    /// <summary>
    /// Splits a JSON number into a significand without trailing zeros and a power of ten, so that the value is
    /// exactly <paramref name="significand"/> × 10^<paramref name="exponent"/>. Zero is 0 × 10^0.
    /// </summary>
    private static bool TryParse(string? text, out BigInteger significand, out int exponent)
    {
        significand = BigInteger.Zero;
        exponent = 0;
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        var position = 0;
        var negative = text[position] == '-';
        if (negative)
        {
            position++;
        }

        var integerStart = position;
        if (position < text.Length && text[position] == '0')
        {
            position++;
        }
        else
        {
            position = SkipDigits(text, position);
        }

        if (position == integerStart)
        {
            return false;
        }

        var integerDigits = text[integerStart..position];
        var fractionDigits = string.Empty;
        if (position < text.Length && text[position] == '.')
        {
            var fractionStart = ++position;
            position = SkipDigits(text, position);
            if (position == fractionStart)
            {
                return false;
            }

            fractionDigits = text[fractionStart..position];
        }

        var exponentNegative = false;
        var exponentDigits = "0";
        if (position < text.Length && text[position] is 'e' or 'E')
        {
            position++;
            if (position < text.Length && text[position] is '+' or '-')
            {
                exponentNegative = text[position] == '-';
                position++;
            }

            var exponentStart = position;
            position = SkipDigits(text, position);
            if (position == exponentStart)
            {
                return false;
            }

            exponentDigits = text[exponentStart..position].TrimStart('0');
        }

        if (position != text.Length)
        {
            return false;
        }

        var digits = (integerDigits + fractionDigits).TrimStart('0');
        var trimmed = digits.TrimEnd('0');
        if (trimmed.Length == 0)
        {
            return true;
        }

        if (trimmed.Length > MaximumSignificantDigits || exponentDigits.Length > MaximumExponentDigits)
        {
            return false;
        }

        // The written exponent has at most nine digits, and each count of digits is less than the longest string
        // that .NET can hold (about 2^30 characters), so the power always fits an int.
        var written = exponentDigits.Length == 0 ? 0 : int.Parse(exponentDigits, CultureInfo.InvariantCulture);
        exponent = (exponentNegative ? -written : written) - fractionDigits.Length + (digits.Length - trimmed.Length);
        significand = BigInteger.Parse(trimmed, CultureInfo.InvariantCulture);
        if (negative)
        {
            significand = -significand;
        }

        return true;
    }

    private static int SkipDigits(string text, int position)
    {
        while (position < text.Length && char.IsAsciiDigit(text[position]))
        {
            position++;
        }

        return position;
    }
}
