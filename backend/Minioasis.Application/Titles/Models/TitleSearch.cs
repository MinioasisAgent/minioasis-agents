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
                .Select(word => new TitleSearchWord(word, word.Replace("-", string.Empty, StringComparison.Ordinal))),
        ];
    }

    /// <summary>The words of the text, split at white space, in the order in which staff typed them.</summary>
    public IReadOnlyList<TitleSearchWord> Words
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
        ArgumentNullException.ThrowIfNull(text);

        var trimmed = text.Trim();
        search = trimmed.Length <= MaximumLength ? new TitleSearch(trimmed) : null;
        return search is not null;
    }
}
