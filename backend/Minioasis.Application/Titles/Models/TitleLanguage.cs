namespace Minioasis.Application.Titles.Models;

/// <summary>
/// One of the languages that a title may have. Minioasis holds them itself, and does not read Koha's category
/// <c>LANG</c> (brief 050, rule 1 and decision 1).
/// </summary>
/// <param name="Code">The MARC 21 language code, which is written as a <c>$a</c> subfield of <c>041</c> (decision 2).</param>
/// <param name="Name">The name that staff see.</param>
public sealed record TitleLanguage(string Code, string Name)
{
    /// <summary>The three languages, in the order in which staff see them (rule 1).</summary>
    public static IReadOnlyList<TitleLanguage> All
    {
        get;
    } =
    [
        new("chi", "Chinese"),
        new("eng", "English"),
        new("may", "Malay"),
    ];

    /// <summary>Whether <paramref name="code"/> is exactly the code of one of the three languages (rules 2 and 4).</summary>
    public static bool IsKnown(string code) =>
        All.Any(language => string.Equals(language.Code, code, StringComparison.Ordinal));

    /// <summary>
    /// The name of the language whose code is exactly <paramref name="code"/>, or the code itself when it is not one of
    /// the three languages (rule 3).
    /// </summary>
    public static string NameOf(string code) =>
        All.FirstOrDefault(language => string.Equals(language.Code, code, StringComparison.Ordinal))?.Name ?? code;
}
