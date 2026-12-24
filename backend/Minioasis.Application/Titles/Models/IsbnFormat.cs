using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Titles.Models;

/// <summary>
/// The checks of an ISBN (brief 013, rule 3). They do not check whether the prefixes of a country and a publisher have
/// been issued, because that list changes. The starts 978, 979, and 9790 belong to the ISBN and ISMN standards.
/// </summary>
internal static class IsbnFormat
{
    private const int ShortLength = 10;
    private const int LongLength = 13;

    /// <summary>The numbers that pass every other check but are only placeholders: ten zeros, and their form of 13 digits.</summary>
    private static readonly string[] Placeholders = ["0000000000", "9780000000002"];

    /// <summary>
    /// The stored form of <paramref name="text"/>, without spaces and hyphens and with a final <c>x</c> as <c>X</c>, when
    /// it passes the four checks. Returns false for any other text.
    /// </summary>
    public static bool TryValid(string text, [NotNullWhen(true)] out string? stored)
    {
        var compact = string.Concat(text.Where(character => character is not (' ' or '-')));
        if (compact.EndsWith('x'))
        {
            compact = compact[..^1] + "X";
        }

        var valid = (IsValidLong(compact) || IsValidShort(compact)) && !Placeholders.Contains(compact, StringComparer.Ordinal);
        stored = valid ? compact : null;
        return valid;
    }

    /// <summary>
    /// 13 ASCII digits that start as the ISBN of a book does (9790 belongs to printed music), and whose sum, multiplied
    /// by 1, 3, 1, 3, and so on, is divisible by 10.
    /// </summary>
    private static bool IsValidLong(string compact) =>
        compact.Length == LongLength
        && compact.All(char.IsAsciiDigit)
        && (compact.StartsWith("978", StringComparison.Ordinal) || compact.StartsWith("979", StringComparison.Ordinal))
        && !compact.StartsWith("9790", StringComparison.Ordinal)
        && compact.Select((digit, index) => (digit - '0') * (index % 2 == 0 ? 1 : 3)).Sum() % 10 == 0;

    /// <summary>9 ASCII digits followed by an ASCII digit or X, with a correct check digit.</summary>
    private static bool IsValidShort(string compact) =>
        compact.Length == ShortLength
        && compact[..^1].All(char.IsAsciiDigit)
        && (char.IsAsciiDigit(compact[^1]) || compact[^1] == 'X')
        && CheckDigit.IsCorrect(compact);
}
