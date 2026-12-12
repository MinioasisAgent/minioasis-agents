using Minioasis.Application.CatalogueLists.Models;

namespace Minioasis.Application.CatalogueLists.Errors;

/// <summary>
/// The operation names that the log carries with every failure of the catalogue lists (brief 026, part 3).
/// </summary>
public static class CatalogueListOperationNames
{
    public const string SearchPublishers = "catalogue_lists.search_publishers";
    public const string AddPublisher = "catalogue_lists.add_publisher";
    public const string DeletePublisher = "catalogue_lists.delete_publisher";
    public const string SearchSources = "catalogue_lists.search_sources";
    public const string AddSource = "catalogue_lists.add_source";
    public const string DeleteSource = "catalogue_lists.delete_source";

    public static string Search(CatalogueList list) => Of(list, SearchPublishers, SearchSources);

    public static string Add(CatalogueList list) => Of(list, AddPublisher, AddSource);

    public static string Delete(CatalogueList list) => Of(list, DeletePublisher, DeleteSource);

    private static string Of(CatalogueList list, string publishers, string sources) => list switch
    {
        CatalogueList.Publishers => publishers,
        CatalogueList.Sources => sources,
        _ => throw new ArgumentOutOfRangeException(nameof(list), list, "An unknown catalogue list."),
    };
}
