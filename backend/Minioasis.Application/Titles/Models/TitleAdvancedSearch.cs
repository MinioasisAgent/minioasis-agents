using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Requests;

namespace Minioasis.Application.Titles.Models;

/// <summary>
/// A valid advanced title search (brief 025, part 3). A title matches when it meets the condition of every filled
/// field, and one of its copies meets every filled copy field (rule 1). A search with no field filled is
/// <see cref="IsEmpty"/>, and lists every title as an empty text does.
/// </summary>
public sealed class TitleAdvancedSearch
{
    private TitleAdvancedSearch(
        IReadOnlyList<SearchTextCondition<TitleTextField>> texts,
        IReadOnlyList<SearchTextCondition<TitleListField>> listTexts,
        IReadOnlyList<TitleListCondition> listEntries,
        string? languageId,
        string? materialTypeId,
        SearchDateRange dateAdded,
        CopyStatusFilter? copyStatus)
    {
        Texts = texts;
        ListTexts = listTexts;
        ListEntries = listEntries;
        LanguageId = languageId;
        MaterialTypeId = materialTypeId;
        DateAdded = dateAdded;
        CopyStatus = copyStatus;
    }

    /// <summary>
    /// The filled text fields, in the order of <see cref="TitleTextField"/>. The words of the ISBN are without their
    /// hyphens (U+002D), because brief 013 stores an ISBN without them (brief 010, rule 1). A word of the ISSN that is a
    /// whole ISSN is in its stored form, as <see cref="TitleSearch.IssnSearchText"/> writes it (brief 048, rule 5).
    /// </summary>
    public IReadOnlyList<SearchTextCondition<TitleTextField>> Texts
    {
        get;
    }

    /// <summary>
    /// The filled list fields, in the order of <see cref="TitleListField"/>: the words that the name of a matching entry
    /// must contain (brief 032, part 2, step 8).
    /// </summary>
    public IReadOnlyList<SearchTextCondition<TitleListField>> ListTexts
    {
        get;
    }

    /// <summary>
    /// The numbers of the entries that match each filled list field, which the use case finds before the titles are
    /// searched (<see cref="WithListEntries"/>). Empty until then.
    /// </summary>
    public IReadOnlyList<TitleListCondition> ListEntries
    {
        get;
    }

    /// <summary>
    /// The code of one of the three languages, which a title must hold, or <c>null</c> (brief 050, rule 4).
    /// </summary>
    public string? LanguageId
    {
        get;
    }

    /// <summary>The material type's code that a title's material type must equal, or <c>null</c>.</summary>
    public string? MaterialTypeId
    {
        get;
    }

    /// <summary>The range of the date on which the title was added.</summary>
    public SearchDateRange DateAdded
    {
        get;
    }

    /// <summary>The status that a copy of the title must have, or <c>null</c>.</summary>
    public CopyStatusFilter? CopyStatus
    {
        get;
    }

    /// <summary>Whether a field of a copy is filled, so that a title matches only through one of its copies.</summary>
    public bool HasCopyConditions =>
        CopyStatus is not null
        || Texts.Any(text => text.Field is TitleTextField.CopyBarcode or TitleTextField.CopyShelfMark)
        || ListTexts.Any(text => text.Field is TitleListField.CopySource);

    /// <summary>Whether no field is filled.</summary>
    public bool IsEmpty =>
        Texts.Count == 0 && ListTexts.Count == 0 && LanguageId is null && MaterialTypeId is null && !DateAdded.IsFilled && CopyStatus is null;

    /// <summary>
    /// Validates the fields by the table of brief 025, part 3, and returns the error of the first problem, or
    /// <c>null</c> with the search. A filled copy status that the contract does not name, or a filled date that is not
    /// <c>YYYY-MM-DD</c>, is an invalid request; then a text of more than 100 characters, or a filled language that is
    /// not exactly the code of one of the three languages after trimming (brief 050, rule 4), is an invalid search; then
    /// a "from" date after its "to" date.
    /// </summary>
    public static ApplicationErrorDefinition? TryCreate(TitleAdvancedSearchRequest request, out TitleAdvancedSearch? search)
    {
        search = null;

        var copyStatusText = AdvancedSearchInput.Filled(request.CopyStatus);
        CopyStatusFilter? copyStatus = copyStatusText switch
        {
            "checked_out" => CopyStatusFilter.CheckedOut,
            "lost" => CopyStatusFilter.Lost,
            "withdrawn" => CopyStatusFilter.Withdrawn,
            "damaged" => CopyStatusFilter.Damaged,
            "not_for_loan" => CopyStatusFilter.NotForLoan,
            _ => null,
        };
        if ((copyStatusText is not null && copyStatus is null)
            || !AdvancedSearchInput.TryDateRange(request.DateAddedFrom, request.DateAddedTo, out var dateAdded))
        {
            return RequestErrorDefinitions.InvalidRequest;
        }

        var texts = new (TitleTextField Field, string? Text)[]
        {
            (TitleTextField.Title, AdvancedSearchInput.Filled(request.Title)),
            (TitleTextField.Author, AdvancedSearchInput.Filled(request.Author)),
            (TitleTextField.Isbn, AdvancedSearchInput.Filled(request.Isbn)),
            (TitleTextField.Issn, AdvancedSearchInput.Filled(request.Issn)),
            (TitleTextField.CopyBarcode, AdvancedSearchInput.Filled(request.CopyBarcode)),
            (TitleTextField.CopyShelfMark, AdvancedSearchInput.Filled(request.CopyShelfMark)),
        };
        var listTexts = new (TitleListField Field, string? Text)[]
        {
            (TitleListField.Publisher, AdvancedSearchInput.Filled(request.Publisher)),
            (TitleListField.Series, AdvancedSearchInput.Filled(request.Series)),
            (TitleListField.Tag, AdvancedSearchInput.Filled(request.Tag)),
            (TitleListField.CopySource, AdvancedSearchInput.Filled(request.CopySource)),
        };
        var languageId = AdvancedSearchInput.Filled(request.LanguageId);
        if (texts.Any(text => AdvancedSearchInput.IsTooLong(text.Text))
            || listTexts.Any(text => AdvancedSearchInput.IsTooLong(text.Text))
            || (languageId is not null && !TitleLanguage.IsKnown(languageId)))
        {
            return TitleErrorDefinitions.InvalidSearch;
        }

        if (dateAdded.IsReversed)
        {
            return TitleErrorDefinitions.InvalidDateRange;
        }

        search = new TitleAdvancedSearch(
            [.. texts.Where(text => text.Text is not null).Select(text => new SearchTextCondition<TitleTextField>(text.Field, Words(text.Field, text.Text!)))],
            [.. listTexts.Where(text => text.Text is not null).Select(text => new SearchTextCondition<TitleListField>(text.Field, AdvancedSearchInput.Words(text.Text!)))],
            [],
            languageId,
            AdvancedSearchInput.Filled(request.MaterialTypeId),
            dateAdded,
            copyStatus);
        return null;
    }

    /// <summary>
    /// The same search with the numbers of the entries that match each filled list field, in the order of
    /// <see cref="ListTexts"/> (brief 032, part 3).
    /// </summary>
    public TitleAdvancedSearch WithListEntries(IReadOnlyList<TitleListCondition> listEntries)
    {
        return new TitleAdvancedSearch(Texts, ListTexts, listEntries, LanguageId, MaterialTypeId, DateAdded, CopyStatus);
    }

    private static string[] Words(TitleTextField field, string text) => field switch
    {
        TitleTextField.Isbn =>
            [.. AdvancedSearchInput.Words(text).Select(word => word.Replace("-", string.Empty, StringComparison.Ordinal))],
        TitleTextField.Issn => [.. AdvancedSearchInput.Words(text).Select(TitleSearch.IssnSearchText)],
        _ => AdvancedSearchInput.Words(text),
    };
}
