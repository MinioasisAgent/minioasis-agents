using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.CatalogueLists.Models;

/// <summary>
/// A valid search of a catalogue list: the words that the name of every matching entry must contain, without regard
/// to letter case (brief 026, part 3, rule 1). An empty text has no words and matches every entry.
/// </summary>
public sealed class CatalogueSearch
{
    /// <summary>The most characters that the text may have after the white space around it is removed.</summary>
    public const int MaximumLength = 100;

    private CatalogueSearch(string text)
    {
        Words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>The words of the text, split at white space, in the order in which staff typed them.</summary>
    public IReadOnlyList<string> Words
    {
        get;
    }

    /// <summary>
    /// Removes the white space around the text, as <see cref="string.Trim()"/> does, and accepts the result when it has
    /// at most <see cref="MaximumLength"/> characters, counted as UTF-16 code units, as for the title search (brief 010,
    /// rule 1).
    /// </summary>
    public static bool TryCreate(string text, [NotNullWhen(true)] out CatalogueSearch? search)
    {
        ArgumentNullException.ThrowIfNull(text);

        var trimmed = text.Trim();
        search = trimmed.Length <= MaximumLength ? new CatalogueSearch(trimmed) : null;
        return search is not null;
    }
}
