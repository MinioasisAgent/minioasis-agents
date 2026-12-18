using Minioasis.Application.CatalogueLists.Models;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.CatalogueLists.UseCases;

/// <summary>
/// The rules that several operations of the catalogue lists share (brief 026, part 3, rules 3 to 5; brief 033, part 3).
/// </summary>
internal static class CatalogueListRules
{
    /// <summary>
    /// The first entry whose name equals <paramref name="name"/> without regard to letter case, by ordinal comparison,
    /// or <c>null</c> when none does.
    /// </summary>
    public static CatalogueEntry? Named(IEnumerable<CatalogueEntry> entries, string name) =>
        entries.FirstOrDefault(entry => string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Whether the entry that was read before it is renamed or removed belongs to <paramref name="list"/>. An entry that
    /// was not found, and an entry of another list, are not found (brief 026, rule 4).
    /// </summary>
    public static bool IsIn([NotNullWhen(true)] CatalogueEntryOfList? entry, CatalogueList list) => entry?.List == list;
}
