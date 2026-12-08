using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Members.Models;

/// <summary>
/// A valid member search and the four ways in which a member matches it (brief 006, part 3, rules 1 and 2).
/// </summary>
public sealed class MemberSearch
{
    /// <summary>The most characters that the text may have after the white space around it is removed.</summary>
    public const int MaximumLength = 100;

    private MemberSearch(string text)
    {
        Text = text;
        CardNumber = text.All(char.IsAsciiDigit) && text.TrimStart('0') is { Length: > 0 } number ? number : null;
        Ic = text.Replace(" ", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal)
            is { Length: > 0 } ic ? ic : null;
        NameWords = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>
    /// The text without the white space around it. A member matches when the mobile number contains it.
    /// </summary>
    public string Text
    {
        get;
    }

    /// <summary>
    /// The card number that matches: the text without its leading zeros, when the text is ASCII digits only.
    /// <c>null</c> when the text is not, and when it is only zeros, because no card number is empty.
    /// </summary>
    public string? CardNumber
    {
        get;
    }

    /// <summary>
    /// The IC that matches: the text without its spaces (U+0020) and hyphens (U+002D), because brief 003, part 3,
    /// stores an IC without them. A member matches when the IC equals it without regard to letter case. <c>null</c>
    /// when nothing else is left, so that no IC is compared.
    /// </summary>
    public string? Ic
    {
        get;
    }

    /// <summary>
    /// The words of the text, split at white space. A member matches when every word is contained in the first name,
    /// the last name, or the Chinese name, without regard to letter case.
    /// </summary>
    public IReadOnlyList<string> NameWords
    {
        get;
    }

    /// <summary>
    /// Removes the white space around the text, as <see cref="string.Trim()"/> does (brief 003, part 3), and accepts
    /// the result when it has 1 to <see cref="MaximumLength"/> characters, counted as UTF-16 code units.
    /// </summary>
    public static bool TryCreate(string text, [NotNullWhen(true)] out MemberSearch? search)
    {
        ArgumentNullException.ThrowIfNull(text);

        var trimmed = text.Trim();
        search = trimmed.Length is >= 1 and <= MaximumLength ? new MemberSearch(trimmed) : null;
        return search is not null;
    }
}
