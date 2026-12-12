using Minioasis.Application.CatalogueLists.Models;

namespace Minioasis.Koha.CatalogueLists.Adapters;

/// <summary>
/// How a catalogue list is kept in Koha: a publisher is a vendor whose <c>type</c> is <c>Publisher</c>, and a source
/// is a vendor whose <c>type</c> is <c>Source</c> (brief 026, decision 1).
/// </summary>
internal static class KohaVendorTypes
{
    public const string Publisher = "Publisher";
    public const string Source = "Source";

    /// <summary>The vendor type that holds the entries of <paramref name="list"/>.</summary>
    public static string Of(CatalogueList list) => list switch
    {
        CatalogueList.Publishers => Publisher,
        CatalogueList.Sources => Source,
        _ => throw new ArgumentOutOfRangeException(nameof(list), list, "An unknown catalogue list."),
    };

    /// <summary>
    /// The catalogue list that a vendor of <paramref name="type"/> belongs to, or <c>null</c> for any other type. The
    /// type is compared without regard to letter case, as Koha's query <c>q</c> compares it when it searches a list
    /// (brief 026, decision 1), so that every vendor that a list shows can also be removed from it.
    /// </summary>
    public static CatalogueList? ListOf(string? type) =>
        string.Equals(type, Publisher, StringComparison.OrdinalIgnoreCase) ? CatalogueList.Publishers
        : string.Equals(type, Source, StringComparison.OrdinalIgnoreCase) ? CatalogueList.Sources
        : null;
}
