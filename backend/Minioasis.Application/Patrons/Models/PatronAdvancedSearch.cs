using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;

namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// A valid advanced patron search (brief 025, part 3). A patron matches when it meets the condition of every filled
/// field (rule 1). A search with no field filled is <see cref="IsEmpty"/>, and lists every patron as an empty text does
/// (rule 3). Brief 042 adds <see cref="Terminated"/>.
/// </summary>
public sealed class PatronAdvancedSearch
{
    private PatronAdvancedSearch(
        string? cardNumber,
        bool matchesNoPatron,
        IReadOnlyList<SearchTextCondition<PatronTextField>> texts,
        string? patronTypeId,
        PatronGender? gender,
        SearchDateRange dateEnrolled,
        SearchDateRange expiryDate,
        bool terminated)
    {
        CardNumber = cardNumber;
        MatchesNoPatron = matchesNoPatron;
        Texts = texts;
        PatronTypeId = patronTypeId;
        Gender = gender;
        DateEnrolled = dateEnrolled;
        ExpiryDate = expiryDate;
        Terminated = terminated;
    }

    /// <summary>
    /// The card number that a patron's card number must equal, as brief 006, rule 2.1, matches it: the box's ASCII
    /// digits without their leading zeros, so <c>0219</c> finds card <c>219</c>. <c>null</c> when the box is not filled,
    /// and when it holds no such card number (<see cref="MatchesNoPatron"/>).
    /// </summary>
    public string? CardNumber
    {
        get;
    }

    /// <summary>
    /// Whether the card number box is filled with a text that is not ASCII digits, or with zeros only. Such a text
    /// matches no card (brief 006, rule 2.1), so the search matches no patron, whatever the other fields hold.
    /// </summary>
    public bool MatchesNoPatron
    {
        get;
    }

    /// <summary>The filled text fields, in the order of <see cref="PatronTextField"/>.</summary>
    public IReadOnlyList<SearchTextCondition<PatronTextField>> Texts
    {
        get;
    }

    /// <summary>The patron type's code that a patron's category must equal, or <c>null</c>.</summary>
    public string? PatronTypeId
    {
        get;
    }

    /// <summary>The gender that a patron's gender must equal, or <c>null</c>.</summary>
    public PatronGender? Gender
    {
        get;
    }

    /// <summary>The range of the date enrolled.</summary>
    public SearchDateRange DateEnrolled
    {
        get;
    }

    /// <summary>The range of the expiry date.</summary>
    public SearchDateRange ExpiryDate
    {
        get;
    }

    /// <summary>
    /// Whether only terminated patrons match, that is, patrons with the attribute <c>TERMINATED</c> (brief 042, rule 1).
    /// <c>false</c> adds no condition (decision 2).
    /// </summary>
    public bool Terminated
    {
        get;
    }

    /// <summary>Whether no field is filled. <see cref="Terminated"/> alone is a filled search (brief 042, rule 2).</summary>
    public bool IsEmpty =>
        CardNumber is null
        && !MatchesNoPatron
        && Texts.Count == 0
        && PatronTypeId is null
        && Gender is null
        && !DateEnrolled.IsFilled
        && !ExpiryDate.IsFilled
        && !Terminated;

    /// <summary>
    /// Validates the fields by the table of brief 025, part 3, and returns the error of the first problem, or
    /// <c>null</c> with the search. A filled gender that is not <c>male</c> or <c>female</c>, or a filled date that is not
    /// <c>YYYY-MM-DD</c>, is an invalid request; then a text of more than 100 characters is an invalid search; then a
    /// "from" date after its "to" date.
    /// </summary>
    public static ApplicationErrorDefinition? TryCreate(PatronAdvancedSearchRequest request, out PatronAdvancedSearch? search)
    {
        search = null;

        var genderText = AdvancedSearchInput.Filled(request.Gender);
        PatronGender? gender = genderText switch
        {
            "male" => PatronGender.Male,
            "female" => PatronGender.Female,
            _ => null,
        };
        if ((genderText is not null && gender is null)
            || !AdvancedSearchInput.TryDateRange(request.DateEnrolledFrom, request.DateEnrolledTo, out var dateEnrolled)
            || !AdvancedSearchInput.TryDateRange(request.ExpiryDateFrom, request.ExpiryDateTo, out var expiryDate))
        {
            return RequestErrorDefinitions.InvalidRequest;
        }

        var cardNumber = AdvancedSearchInput.Filled(request.CardNumber);
        var texts = new (PatronTextField Field, string? Text)[]
        {
            (PatronTextField.FirstName, AdvancedSearchInput.Filled(request.FirstName)),
            (PatronTextField.LastName, AdvancedSearchInput.Filled(request.LastName)),
            (PatronTextField.ChineseName, AdvancedSearchInput.Filled(request.ChineseName)),
            (PatronTextField.IdNumber, AdvancedSearchInput.Filled(request.IdNumber)),
            (PatronTextField.Mobile, AdvancedSearchInput.Filled(request.Mobile)),
            (PatronTextField.Email, AdvancedSearchInput.Filled(request.Email)),
            (PatronTextField.AddressLine1, AdvancedSearchInput.Filled(request.AddressLine1)),
            (PatronTextField.AddressLine2, AdvancedSearchInput.Filled(request.AddressLine2)),
            (PatronTextField.City, AdvancedSearchInput.Filled(request.City)),
            (PatronTextField.State, AdvancedSearchInput.Filled(request.State)),
            (PatronTextField.Postcode, AdvancedSearchInput.Filled(request.Postcode)),
            (PatronTextField.Country, AdvancedSearchInput.Filled(request.Country)),
            (PatronTextField.Note, AdvancedSearchInput.Filled(request.Note)),
        };
        if (AdvancedSearchInput.IsTooLong(cardNumber) || texts.Any(text => AdvancedSearchInput.IsTooLong(text.Text)))
        {
            return PatronErrorDefinitions.InvalidSearch;
        }

        if (dateEnrolled.IsReversed || expiryDate.IsReversed)
        {
            return PatronErrorDefinitions.InvalidDateRange;
        }

        var cardNumberDigits = cardNumber is not null && cardNumber.All(char.IsAsciiDigit) && cardNumber.TrimStart('0') is { Length: > 0 } number
            ? number
            : null;
        search = new PatronAdvancedSearch(
            cardNumberDigits,
            cardNumber is not null && cardNumberDigits is null,
            [
                .. texts.Where(text => text.Text is not null)
                    .Select(text => new SearchTextCondition<PatronTextField>(text.Field, AdvancedSearchInput.Words(text.Text!))),
            ],
            AdvancedSearchInput.Filled(request.PatronTypeId),
            gender,
            dateEnrolled,
            expiryDate,
            request.Terminated == true);
        return null;
    }
}
