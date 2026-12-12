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
        string? materialTypeId,
        SearchDateRange dateAdded,
        CopyStatusFilter? copyStatus)
    {
        Texts = texts;
        MaterialTypeId = materialTypeId;
        DateAdded = dateAdded;
        CopyStatus = copyStatus;
    }

    /// <summary>
    /// The filled text fields, in the order of <see cref="TitleTextField"/>. The words of the ISBN are without their
    /// hyphens (U+002D), because brief 013 stores an ISBN without them (brief 010, rule 1).
    /// </summary>
    public IReadOnlyList<SearchTextCondition<TitleTextField>> Texts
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
        || Texts.Any(text => text.Field is TitleTextField.CopyBarcode or TitleTextField.CopyShelfMark or TitleTextField.CopySource);

    /// <summary>Whether no field is filled.</summary>
    public bool IsEmpty => Texts.Count == 0 && MaterialTypeId is null && !DateAdded.IsFilled && CopyStatus is null;

    /// <summary>
    /// Validates the fields by the table of brief 025, part 3, and returns the error of the first problem, or
    /// <c>null</c> with the search. A filled copy status that the contract does not name, or a filled date that is not
    /// <c>YYYY-MM-DD</c>, is an invalid request; then a text of more than 100 characters is an invalid search; then a
    /// "from" date after its "to" date.
    /// </summary>
    public static ApplicationErrorDefinition? TryCreate(TitleAdvancedSearchRequest request, out TitleAdvancedSearch? search)
    {
        ArgumentNullException.ThrowIfNull(request);
        search = null;

        if (!TryCopyStatus(request.CopyStatus, out var copyStatus)
            || !AdvancedSearchInput.TryDateRange(request.DateAddedFrom, request.DateAddedTo, out var dateAdded))
        {
            return TitleErrorDefinitions.InvalidRequest;
        }

        var texts = new (TitleTextField Field, string? Text)[]
        {
            (TitleTextField.Title, AdvancedSearchInput.Filled(request.Title)),
            (TitleTextField.Author, AdvancedSearchInput.Filled(request.Author)),
            (TitleTextField.Isbn, AdvancedSearchInput.Filled(request.Isbn)),
            (TitleTextField.Publisher, AdvancedSearchInput.Filled(request.Publisher)),
            (TitleTextField.CopyBarcode, AdvancedSearchInput.Filled(request.CopyBarcode)),
            (TitleTextField.CopyShelfMark, AdvancedSearchInput.Filled(request.CopyShelfMark)),
            (TitleTextField.CopySource, AdvancedSearchInput.Filled(request.CopySource)),
        };
        if (texts.Any(text => AdvancedSearchInput.IsTooLong(text.Text)))
        {
            return TitleErrorDefinitions.InvalidSearch;
        }

        if (dateAdded.IsReversed)
        {
            return TitleErrorDefinitions.InvalidDateRange;
        }

        search = new TitleAdvancedSearch(
            [.. texts.Where(text => text.Text is not null).Select(text => new SearchTextCondition<TitleTextField>(text.Field, Words(text.Field, text.Text!)))],
            AdvancedSearchInput.Filled(request.MaterialTypeId),
            dateAdded,
            copyStatus);
        return null;
    }

    private static string[] Words(TitleTextField field, string text) =>
        field == TitleTextField.Isbn
            ? [.. AdvancedSearchInput.Words(text).Select(word => word.Replace("-", string.Empty, StringComparison.Ordinal))]
            : AdvancedSearchInput.Words(text);

    private static bool TryCopyStatus(string? value, out CopyStatusFilter? status)
    {
        var filled = AdvancedSearchInput.Filled(value);
        status = filled switch
        {
            "checked_out" => CopyStatusFilter.CheckedOut,
            "lost" => CopyStatusFilter.Lost,
            "withdrawn" => CopyStatusFilter.Withdrawn,
            "damaged" => CopyStatusFilter.Damaged,
            "not_for_loan" => CopyStatusFilter.NotForLoan,
            _ => null,
        };
        return filled is null || status is not null;
    }
}
