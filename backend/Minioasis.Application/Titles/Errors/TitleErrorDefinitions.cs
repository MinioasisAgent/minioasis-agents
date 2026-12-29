using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Titles.Errors;

/// <summary>
/// The errors of the title capability that a client can act on (brief 010, part 3; brief 013, part 3; brief 014, part 3;
/// brief 026, part 3; brief 031, part 3; brief 032, part 3; brief 048, part 3; brief 055, part 3; brief 059, part 3).
/// </summary>
public static class TitleErrorDefinitions
{
    public static readonly ApplicationErrorDefinition InvalidSearch =
        new("titles.invalid_search", ApplicationErrorCategory.Validation);

    /// <summary>A "from" date of the advanced search after its "to" date (brief 025, part 3, and decision 9).</summary>
    public static readonly ApplicationErrorDefinition InvalidDateRange =
        new("titles.invalid_date_range", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidPage =
        new("titles.invalid_page", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidTitle =
        new("titles.invalid_title", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidMaterialType =
        new("titles.invalid_material_type", ApplicationErrorCategory.Validation);

    /// <summary>The ISBN is missing although the title is not marked as having none (brief 032, rule 1).</summary>
    public static readonly ApplicationErrorDefinition IsbnRequired =
        new("titles.isbn_required", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidIsbn =
        new("titles.invalid_isbn", ApplicationErrorCategory.Validation);

    /// <summary>An ISSN that breaks brief 048, rule 1.</summary>
    public static readonly ApplicationErrorDefinition InvalidIssn =
        new("titles.invalid_issn", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidClassMark =
        new("titles.invalid_class_mark", ApplicationErrorCategory.Validation);

    /// <summary>The author is missing although the title is not marked as having none (brief 032, rule 7).</summary>
    public static readonly ApplicationErrorDefinition AuthorRequired =
        new("titles.author_required", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidAuthor =
        new("titles.invalid_author", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidPublisher =
        new("titles.invalid_publisher", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidSeries =
        new("titles.invalid_series", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidSubject =
        new("titles.invalid_subject", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidLanguage =
        new("titles.invalid_language", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidTag =
        new("titles.invalid_tag", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidBinding =
        new("titles.invalid_binding", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidBarcode =
        new("titles.invalid_barcode", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidShelfMark =
        new("titles.invalid_shelf_mark", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidSource =
        new("titles.invalid_source", ApplicationErrorCategory.Validation);

    /// <summary>A price that breaks brief 031, rule 1.</summary>
    public static readonly ApplicationErrorDefinition InvalidPrice =
        new("titles.invalid_price", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidIdentifier =
        new("titles.invalid_identifier", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition NotFound =
        new("titles.not_found", ApplicationErrorCategory.NotFound);

    public static readonly ApplicationErrorDefinition BarcodeInUse =
        new("titles.barcode_in_use", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition InvalidCopyIdentifier =
        new("titles.invalid_copy_identifier", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition CopyNotFound =
        new("titles.copy_not_found", ApplicationErrorCategory.NotFound);

    /// <summary>No copy of any title has the barcode (brief 059, rule 2).</summary>
    public static readonly ApplicationErrorDefinition BarcodeNotFound =
        new("titles.barcode_not_found", ApplicationErrorCategory.NotFound);

    public static readonly ApplicationErrorDefinition HasCopies =
        new("titles.has_copies", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition CopyOnLoan =
        new("titles.copy_on_loan", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition CopyReserved =
        new("titles.copy_reserved", ApplicationErrorCategory.Conflict);

    /// <summary>A copy that is reserved for a patron and therefore not withdrawn (brief 055, rule 1).</summary>
    public static readonly ApplicationErrorDefinition CopySetAside =
        new("titles.copy_set_aside", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition CopyNotRemoved =
        new("titles.copy_not_removed", ApplicationErrorCategory.Conflict);
}
