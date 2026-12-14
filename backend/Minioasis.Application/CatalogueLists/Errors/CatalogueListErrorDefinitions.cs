using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.CatalogueLists.Errors;

/// <summary>
/// The errors of the catalogue lists that a client can act on (brief 026, part 3; brief 033, part 3).
/// </summary>
[ErrorDefinitions]
public static class CatalogueListErrorDefinitions
{
    public static readonly ApplicationErrorDefinition InvalidRequest =
        new("catalogue_lists.invalid_request", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidSearch =
        new("catalogue_lists.invalid_search", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidPage =
        new("catalogue_lists.invalid_page", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidName =
        new("catalogue_lists.invalid_name", ApplicationErrorCategory.Validation);

    /// <summary>The placeholder <c>{name}</c> holds the name of the request without the white space around it.</summary>
    public static readonly ApplicationErrorDefinition NameInUse =
        new("catalogue_lists.name_in_use", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition InvalidIdentifier =
        new("catalogue_lists.invalid_identifier", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition NotFound =
        new("catalogue_lists.not_found", ApplicationErrorCategory.NotFound);

    /// <summary>
    /// A title or a copy still uses the entry, so it is not removed (brief 033, rule 3). The placeholder <c>{name}</c>
    /// holds the entry's name as the library system holds it.
    /// </summary>
    public static readonly ApplicationErrorDefinition InUse =
        new("catalogue_lists.in_use", ApplicationErrorCategory.Conflict);
}
