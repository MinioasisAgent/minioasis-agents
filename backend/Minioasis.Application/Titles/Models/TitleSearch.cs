using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Titles.Models;

/// <summary>
/// A valid title search: the words that every matching title must contain (brief 010, part 3, rule 1). An empty text
/// has no words and matches every title.
/// </summary>
public sealed class TitleSearch
{
    /// <summary>The most characters that the text may have after the white space around it is removed.</summary>
    public const int MaximumLength = 100;

    private TitleSearch(string text)
    {
        Words =
        [
            .. text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                .Select(word => new Word(word, word.Replace("-", string.Empty, StringComparison.Ordinal))),
        ];
    }

    /// <summary>The words of the text, split at white space, in the order in which staff typed them.</summary>
    public IReadOnlyList<Word> Words
    {
        get;
    }

    /// <summary>Whether the text is empty, so that every title matches.</summary>
    public bool MatchesEveryTitle => Words.Count == 0;

    /// <summary>
    /// Removes the white space around the text, as <see cref="string.Trim()"/> does, and accepts the result when it has
    /// at most <see cref="MaximumLength"/> characters, counted as UTF-16 code units, as for the patron search.
    /// </summary>
    public static bool TryCreate(string text, [NotNullWhen(true)] out TitleSearch? search)
    {
        var trimmed = text.Trim();
        search = trimmed.Length <= MaximumLength ? new TitleSearch(trimmed) : null;
        return search is not null;
    }

    /// <summary>
    /// One word of a title search (brief 010, part 3, rule 1; brief 041, rule 1). A title matches the word when its
    /// title, its author, or the barcode of one of its copies contains <see cref="Text"/>, or its ISBN contains
    /// <see cref="IsbnText"/>, without regard to letter case.
    /// </summary>
    /// <param name="Text">The word as staff typed it, which the title, the author, and the barcode are compared with.</param>
    /// <param name="IsbnText">
    /// The word without its hyphens (U+002D), because brief 013 stores an ISBN without them. It is empty when the word is
    /// only hyphens, and every ISBN then contains it.
    /// </param>
    public sealed record Word(string Text, string IsbnText);
}
