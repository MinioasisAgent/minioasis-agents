using Minioasis.Application.CatalogueLists.Models;

namespace Minioasis.Application.CatalogueLists.Errors;

/// <summary>
/// The operation names that the log carries with every failure of the catalogue lists (brief 026, part 3; brief 032,
/// part 3).
/// </summary>
public static class CatalogueListOperationNames
{
    public const string SearchPublishers = "catalogue_lists.search_publishers";
    public const string AddPublisher = "catalogue_lists.add_publisher";
    public const string DeletePublisher = "catalogue_lists.delete_publisher";
    public const string SearchSources = "catalogue_lists.search_sources";
    public const string AddSource = "catalogue_lists.add_source";
    public const string DeleteSource = "catalogue_lists.delete_source";
    public const string SearchSeries = "catalogue_lists.search_series";
    public const string AddSeries = "catalogue_lists.add_series";
    public const string SearchTags = "catalogue_lists.search_tags";
    public const string AddTag = "catalogue_lists.add_tag";

    public static string Search(CatalogueList list) => list switch
    {
        CatalogueList.Publishers => SearchPublishers,
        CatalogueList.Sources => SearchSources,
        CatalogueList.Series => SearchSeries,
        CatalogueList.Tags => SearchTags,
        _ => throw new ArgumentOutOfRangeException(nameof(list), list, "An unknown catalogue list."),
    };

    public static string Add(CatalogueList list) => list switch
    {
        CatalogueList.Publishers => AddPublisher,
        CatalogueList.Sources => AddSource,
        CatalogueList.Series => AddSeries,
        CatalogueList.Tags => AddTag,
        _ => throw new ArgumentOutOfRangeException(nameof(list), list, "An unknown catalogue list."),
    };

    /// <summary>Only the publisher list and the source list have a route that removes an entry (brief 026, part 3).</summary>
    public static string Delete(CatalogueList list) => list switch
    {
        CatalogueList.Publishers => DeletePublisher,
        CatalogueList.Sources => DeleteSource,
        _ => throw new ArgumentOutOfRangeException(nameof(list), list, "A catalogue list without a remove route."),
    };
}
