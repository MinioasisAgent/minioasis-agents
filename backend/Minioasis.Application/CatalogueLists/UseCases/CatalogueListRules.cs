using Minioasis.Application.CatalogueLists.Errors;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Outcomes;
using Minioasis.Application.CatalogueLists.Results;
using Minioasis.Application.Shared.Errors;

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
    /// The error of the read of an entry before it is renamed or removed, or <c>null</c> when the entry was found in
    /// <paramref name="list"/>. An entry of another list is not found (brief 026, rule 4).
    /// </summary>
    public static ApplicationErrorDefinition? ErrorOf(ReadCatalogueEntryGatewayResult read, CatalogueList list) =>
        read.Outcome switch
        {
            ReadCatalogueEntryOutcome.Found when read.List == list => null,
            ReadCatalogueEntryOutcome.Found or ReadCatalogueEntryOutcome.NotFound => CatalogueListErrorDefinitions.NotFound,
            ReadCatalogueEntryOutcome.AuthenticationFailed => KohaErrorDefinitions.AuthenticationFailed,
            ReadCatalogueEntryOutcome.InvalidResponse => KohaErrorDefinitions.InvalidResponse,
            ReadCatalogueEntryOutcome.Unavailable => KohaErrorDefinitions.Unavailable,
            _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {read.Outcome}."),
        };
}
