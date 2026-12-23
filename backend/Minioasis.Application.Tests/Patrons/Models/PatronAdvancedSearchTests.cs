using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Xunit;

namespace Minioasis.Application.Tests.Patrons.Models;

/// <summary>The advanced patron search of brief 025, part 3: what each field becomes, and the error table.</summary>
public sealed class PatronAdvancedSearchTests
{
    [Fact]
    public void Rule_025_1_every_filled_field_gives_its_condition_with_its_words()
    {
        var search = Create(new PatronAdvancedSearchRequest
        {
            CardNumber = " 0219 ",
            FirstName = " mei  LING ",
            LastName = "Tan",
            ChineseName = "美玲",
            IdNumber = "9001 01",
            Mobile = "345",
            Email = "tan@",
            AddressLine1 = "Jalan Ampang",
            AddressLine2 = "Taman",
            City = "Kuala Lumpur",
            State = "Selangor",
            Postcode = "502",
            Country = "Malaysia",
            Note = "cash",
            PatronTypeId = " FREE ",
            Gender = "female",
            DateEnrolledFrom = "2026-01-01",
            DateEnrolledTo = "2026-12-31",
            ExpiryDateFrom = "2027-01-01",
            ExpiryDateTo = " 2027-01-01 ",
            Terminated = true,
        });

        Assert.Equal("219", search.CardNumber);
        Assert.Equal(
            [
                (PatronTextField.FirstName, "mei|LING"),
                (PatronTextField.LastName, "Tan"),
                (PatronTextField.ChineseName, "美玲"),
                (PatronTextField.IdNumber, "9001|01"),
                (PatronTextField.Mobile, "345"),
                (PatronTextField.Email, "tan@"),
                (PatronTextField.AddressLine1, "Jalan|Ampang"),
                (PatronTextField.AddressLine2, "Taman"),
                (PatronTextField.City, "Kuala|Lumpur"),
                (PatronTextField.State, "Selangor"),
                (PatronTextField.Postcode, "502"),
                (PatronTextField.Country, "Malaysia"),
                (PatronTextField.Note, "cash"),
            ],
            search.Texts.Select(text => (text.Field, string.Join('|', text.Words))));
        Assert.Equal(("FREE", PatronGender.Female), (search.PatronTypeId, search.Gender));
        Assert.Equal(new SearchDateRange(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31)), search.DateEnrolled);
        Assert.Equal(new SearchDateRange(new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 1)), search.ExpiryDate);
        Assert.True(search.Terminated);
        Assert.False(search.IsEmpty);
    }

    [Fact]
    public void A_missing_value_null_and_a_text_empty_after_trimming_are_not_filled()
    {
        var search = Create(new PatronAdvancedSearchRequest
        {
            FirstName = "  ",
            LastName = null,
            IdNumber = "\t",
            PatronTypeId = " ",
            Gender = "",
            DateEnrolledFrom = " ",
            ExpiryDateTo = "",
            Terminated = null,
        });

        Assert.True(search.IsEmpty);
        Assert.Empty(search.Texts);
        Assert.Equal((SearchDateRange.None, SearchDateRange.None), (search.DateEnrolled, search.ExpiryDate));
    }

    [Theory]
    [InlineData("219", "219")]
    [InlineData("000219", "219")]
    public void A_card_number_of_digits_loses_its_leading_zeros_as_in_brief_006(string box, string expected)
    {
        var search = Create(new PatronAdvancedSearchRequest { CardNumber = box });

        Assert.Equal(expected, search.CardNumber);
        Assert.False(search.MatchesNoPatron);
    }

    [Theory]
    [InlineData("A12")]
    [InlineData("12A")]
    [InlineData("12 34")]
    [InlineData("１２")]
    [InlineData("0")]
    [InlineData("000")]
    public void A_card_number_box_that_is_not_ascii_digits_without_leading_zeros_matches_no_patron_as_in_brief_006(string box)
    {
        var search = Create(new PatronAdvancedSearchRequest { CardNumber = box, City = "Ipoh" });

        Assert.True(search.MatchesNoPatron);
        Assert.Null(search.CardNumber);
        Assert.False(search.IsEmpty);
    }

    [Fact]
    public void A_card_number_box_that_is_too_long_is_refused_before_it_matches_no_patron()
    {
        var request = new PatronAdvancedSearchRequest { CardNumber = new string('A', 101) };

        Assert.Same(PatronErrorDefinitions.InvalidSearch, PatronAdvancedSearch.TryCreate(request, out _));
    }

    [Theory]
    [InlineData("male", PatronGender.Male)]
    [InlineData("female", PatronGender.Female)]
    public void A_gender_is_male_or_female(string gender, PatronGender expected)
    {
        Assert.Equal(expected, Create(new PatronAdvancedSearchRequest { Gender = gender }).Gender);
    }

    [Fact]
    public void Brief_042_rule_2_terminated_true_alone_is_not_an_empty_search()
    {
        var search = Create(new PatronAdvancedSearchRequest { Terminated = true });

        Assert.True(search.Terminated);
        Assert.False(search.IsEmpty);
    }

    [Fact]
    public void Brief_042_terminated_false_is_not_filled()
    {
        var search = Create(new PatronAdvancedSearchRequest { Terminated = false });

        Assert.False(search.Terminated);
        Assert.True(search.IsEmpty);
    }

    [Fact]
    public void A_date_pair_may_have_only_one_date()
    {
        var search = Create(new PatronAdvancedSearchRequest { DateEnrolledTo = "2026-12-31", ExpiryDateFrom = "2027-01-01" });

        Assert.Equal(new SearchDateRange(null, new DateOnly(2026, 12, 31)), search.DateEnrolled);
        Assert.Equal(new SearchDateRange(new DateOnly(2027, 1, 1), null), search.ExpiryDate);
    }

    public static TheoryData<string, PatronAdvancedSearchRequest> InvalidRequests => new()
    {
        { "gender M", new PatronAdvancedSearchRequest { Gender = "M" } },
        { "gender Male", new PatronAdvancedSearchRequest { Gender = "Male" } },
        { "date without leading zeros", new PatronAdvancedSearchRequest { DateEnrolledFrom = "2026-1-01" } },
        { "date in another order", new PatronAdvancedSearchRequest { DateEnrolledTo = "31/12/2026" } },
        { "date that does not exist", new PatronAdvancedSearchRequest { ExpiryDateFrom = "2026-02-30" } },
        { "date with a time", new PatronAdvancedSearchRequest { ExpiryDateTo = "2026-12-31T00:00:00" } },
        { "bad date beside a long text", new PatronAdvancedSearchRequest { Note = new string('a', 101), ExpiryDateTo = "x" } },
    };

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public void Refuses_a_value_that_the_contract_does_not_allow_as_an_invalid_request(string name, PatronAdvancedSearchRequest request)
    {
        Assert.True(PatronAdvancedSearch.TryCreate(request, out _) == RequestErrorDefinitions.InvalidRequest, name);
    }

    [Theory]
    [InlineData(nameof(PatronAdvancedSearchRequest.CardNumber))]
    [InlineData(nameof(PatronAdvancedSearchRequest.FirstName))]
    [InlineData(nameof(PatronAdvancedSearchRequest.AddressLine1))]
    [InlineData(nameof(PatronAdvancedSearchRequest.Note))]
    public void Refuses_a_text_of_more_than_100_characters_after_trimming_as_an_invalid_search(string field)
    {
        var property = typeof(PatronAdvancedSearchRequest).GetProperty(field)!;
        var longest = new PatronAdvancedSearchRequest();
        property.SetValue(longest, "  " + new string('7', 100) + "  ");
        var tooLong = new PatronAdvancedSearchRequest();
        property.SetValue(tooLong, new string('7', 101));

        Assert.Null(PatronAdvancedSearch.TryCreate(longest, out _));
        Assert.Same(PatronErrorDefinitions.InvalidSearch, PatronAdvancedSearch.TryCreate(tooLong, out var search));
        Assert.Null(search);
    }

    [Theory]
    [InlineData("2026-12-31", "2026-12-30", null, null)]
    [InlineData(null, null, "2027-01-02", "2027-01-01")]
    public void Refuses_a_from_date_after_its_to_date_as_an_invalid_date_range(
        string? enrolledFrom, string? enrolledTo, string? expiryFrom, string? expiryTo)
    {
        var request = new PatronAdvancedSearchRequest
        {
            DateEnrolledFrom = enrolledFrom,
            DateEnrolledTo = enrolledTo,
            ExpiryDateFrom = expiryFrom,
            ExpiryDateTo = expiryTo,
        };

        var error = PatronAdvancedSearch.TryCreate(request, out _);

        Assert.Same(PatronErrorDefinitions.InvalidDateRange, error);
        Assert.Equal("patrons.invalid_date_range", error!.Code);
    }

    [Fact]
    public void A_text_that_is_too_long_is_reported_before_reversed_dates()
    {
        var request = new PatronAdvancedSearchRequest { City = new string('a', 101), DateEnrolledFrom = "2026-12-31", DateEnrolledTo = "2026-01-01" };

        Assert.Same(PatronErrorDefinitions.InvalidSearch, PatronAdvancedSearch.TryCreate(request, out _));
    }

    private static PatronAdvancedSearch Create(PatronAdvancedSearchRequest request)
    {
        Assert.Null(PatronAdvancedSearch.TryCreate(request, out var search));
        return search!;
    }
}
