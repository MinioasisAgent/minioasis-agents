using System.Globalization;

namespace Minioasis.Application.Patrons.Policies;

/// <summary>
/// Derives the code of a new patron type from its name (brief 004, part 3, "Add", step 2).
/// </summary>
public static class PatronTypeCodePolicy
{
    /// <summary>The length of Koha's category code, which the code never exceeds.</summary>
    private const int MaximumLength = 10;

    /// <summary>The code when the name has no ASCII letter or digit.</summary>
    private const string Fallback = "TYPE";

    /// <summary>
    /// Takes every ASCII letter and digit of <paramref name="name"/>, in order and in upper case, and keeps the first
    /// 10; without any, <c>TYPE</c>. If a code of <paramref name="existingCodes"/> equals it without regard to letter
    /// case, the first of the numbers 2, 3, 4, and so on, appended to the start of that result so that the code has at
    /// most 10 characters, that no existing code equals.
    /// </summary>
    /// <param name="name">The name of the new patron type.</param>
    /// <param name="existingCodes">The codes of every category in Koha, of any category type.</param>
    public static string Derive(string name, IEnumerable<string> existingCodes)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(existingCodes);

        var taken = existingCodes.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var first = FirstResult(name);
        if (!taken.Contains(first))
        {
            return first;
        }

        for (var number = 2; ; number++)
        {
            var suffix = number.ToString(CultureInfo.InvariantCulture);
            var candidate = first[..Math.Min(first.Length, MaximumLength - suffix.Length)] + suffix;
            if (!taken.Contains(candidate))
            {
                return candidate;
            }
        }
    }

    private static string FirstResult(string name)
    {
        var letters = new string([.. name.Where(char.IsAsciiLetterOrDigit).Take(MaximumLength).Select(char.ToUpperInvariant)]);
        return letters.Length == 0 ? Fallback : letters;
    }
}
