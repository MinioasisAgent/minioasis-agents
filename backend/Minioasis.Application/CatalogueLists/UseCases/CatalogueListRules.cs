using Minioasis.Application.CatalogueLists.Models;

namespace Minioasis.Application.CatalogueLists.UseCases;

/// <summary>
/// The rule that adding an entry and the checks of a publisher and a source share (brief 026, part 3, rules 3 and 5).
/// </summary>
internal static class CatalogueListRules
{
    /// <summary>
    /// The first entry whose name equals <paramref name="name"/> without regard to letter case, by ordinal comparison,
    /// or <c>null</c> when none does.
    /// </summary>
    public static CatalogueEntry? Named(IEnumerable<CatalogueEntry> entries, string name) =>
        entries.FirstOrDefault(entry => string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase));
}
