using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Titles.Models;

/// <summary>
/// The form in which a title's ISSN is stored in the library system: four characters, a hyphen, and four characters,
/// such as <c>0376-4583</c> (brief 048, rule 1 and decision 2).
/// </summary>
internal static class IssnFormat
{
    private const int Length = 8;
    private const int HalfLength = 4;

    /// <summary>
    /// The stored form of <paramref name="text"/> when, once every space and hyphen is removed, it is seven ASCII digits
    /// followed by an ASCII digit, <c>X</c>, or <c>x</c>. A lower-case <c>x</c> becomes <c>X</c>. The check digit is not
    /// tested. Returns false for any other text.
    /// </summary>
    public static bool TryStoredForm(string text, [NotNullWhen(true)] out string? stored)
    {
        var compact = string.Concat(text.Where(character => character is not (' ' or '-')));
        var valid = compact.Length == Length
            && compact[..^1].All(char.IsAsciiDigit)
            && (char.IsAsciiDigit(compact[^1]) || compact[^1] is 'X' or 'x');
        stored = valid ? $"{compact[..HalfLength]}-{compact[HalfLength..^1]}{char.ToUpperInvariant(compact[^1])}" : null;
        return valid;
    }
}
