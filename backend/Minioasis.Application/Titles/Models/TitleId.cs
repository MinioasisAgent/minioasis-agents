using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Minioasis.Application.Titles.Models;

/// <summary>
/// The Koha number of a title (the biblionumber): a whole number from 1 to 2147483647 (brief 012, rule 1; brief 013,
/// rule 1). It also names the title's cover.
/// </summary>
public sealed record TitleId
{
    private TitleId(int value)
    {
        Value = value;
    }

    public int Value
    {
        get;
    }

    /// <summary>
    /// Accepts one or more ASCII digits without a leading zero, whose value fits in a 32-bit signed integer, as for
    /// the item number of <c>getItem</c> (brief 001). Whitespace, a sign, a decimal point, or any other character is
    /// refused.
    /// </summary>
    public static bool TryCreate(string? text, [NotNullWhen(true)] out TitleId? titleId)
    {
        titleId = IsDigitsWithoutLeadingZero(text)
            && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
                ? new TitleId(value)
                : null;
        return titleId is not null;
    }

    /// <summary>Accepts a positive number, such as one that Koha returned.</summary>
    public static bool TryCreate(int value, [NotNullWhen(true)] out TitleId? titleId)
    {
        titleId = value > 0 ? new TitleId(value) : null;
        return titleId is not null;
    }

    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);

    private static bool IsDigitsWithoutLeadingZero([NotNullWhen(true)] string? text) =>
        !string.IsNullOrEmpty(text) && text[0] != '0' && text.All(char.IsAsciiDigit);
}
