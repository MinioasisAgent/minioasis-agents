using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.CatalogueLists.Models;

/// <summary>
/// The name of a new entry of a catalogue list (brief 026, part 3, rule 2).
/// </summary>
public static class CatalogueEntryName
{
    /// <summary>The most characters that a name may have.</summary>
    public const int MaximumLength = 255;

    /// <summary>
    /// Removes the white space around the text as brief 003, part 3, defines it, which is what
    /// <see cref="string.Trim()"/> removes, and accepts the result when it has from 1 to <see cref="MaximumLength"/>
    /// characters, counted as UTF-16 code units.
    /// </summary>
    public static bool TryCreate(string text, [NotNullWhen(true)] out string? name)
    {
        ArgumentNullException.ThrowIfNull(text);

        var trimmed = text.Trim();
        name = trimmed.Length is >= 1 and <= MaximumLength ? trimmed : null;
        return name is not null;
    }
}
