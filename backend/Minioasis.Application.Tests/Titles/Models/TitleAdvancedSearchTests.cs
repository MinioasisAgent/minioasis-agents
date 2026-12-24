using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Requests;
using Xunit;

namespace Minioasis.Application.Tests.Titles.Models;

/// <summary>The advanced title search of brief 025, part 3: what each field becomes, and the error table.</summary>
public sealed class TitleAdvancedSearchTests
{
    [Fact]
    public void Rule_025_1_every_filled_field_gives_its_condition_and_the_isbn_loses_its_hyphens()
    {
        var search = Create(new TitleAdvancedSearchRequest
        {
            Title = " little  Prince ",
            Author = "Saint",
            Isbn = "978-0 15601",
            Issn = "0376-458x",
            Publisher = "Harcourt",
            Series = " Little  Poets ",
            Tag = "拼音",
            LanguageId = " may ",
            MaterialTypeId = " BK ",
            DateAddedFrom = "2026-12-01",
            DateAddedTo = "2026-12-31",
            CopyBarcode = "000123",
            CopyShelfMark = "823 SAI",
            CopySource = "Donation",
            CopyStatus = "checked_out",
        });

        Assert.Equal(
            [
                (TitleTextField.Title, "little|Prince"),
                (TitleTextField.Author, "Saint"),
                (TitleTextField.Isbn, "9780|15601"),
                (TitleTextField.Issn, "0376-458X"),
                (TitleTextField.CopyBarcode, "000123"),
                (TitleTextField.CopyShelfMark, "823|SAI"),
            ],
            search.Texts.Select(text => (text.Field, string.Join('|', text.Words))));
        Assert.Equal(
            [
                (TitleListField.Publisher, "Harcourt"),
                (TitleListField.Series, "Little|Poets"),
                (TitleListField.Tag, "拼音"),
                (TitleListField.CopySource, "Donation"),
            ],
            search.ListTexts.Select(text => (text.Field, string.Join('|', text.Words))));
        Assert.Empty(search.ListEntries);
        Assert.Equal("may", search.LanguageId);
        Assert.Equal("BK", search.MaterialTypeId);
        Assert.Equal(new SearchDateRange(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)), search.DateAdded);
        Assert.Equal(CopyStatusFilter.CheckedOut, search.CopyStatus);
        Assert.True(search.HasCopyConditions);
        Assert.False(search.IsEmpty);
    }

    [Theory]
    [InlineData("checked_out", CopyStatusFilter.CheckedOut)]
    [InlineData("lost", CopyStatusFilter.Lost)]
    [InlineData("withdrawn", CopyStatusFilter.Withdrawn)]
    [InlineData("damaged", CopyStatusFilter.Damaged)]
    [InlineData("not_for_loan", CopyStatusFilter.NotForLoan)]
    public void Rule_025_6_each_copy_status_of_the_contract_is_a_copy_condition(string status, CopyStatusFilter expected)
    {
        var search = Create(new TitleAdvancedSearchRequest { CopyStatus = status });

        Assert.Equal(expected, search.CopyStatus);
        Assert.True(search.HasCopyConditions);
    }

    [Theory]
    [InlineData(nameof(TitleAdvancedSearchRequest.CopyBarcode), true)]
    [InlineData(nameof(TitleAdvancedSearchRequest.CopyShelfMark), true)]
    [InlineData(nameof(TitleAdvancedSearchRequest.CopySource), true)]
    [InlineData(nameof(TitleAdvancedSearchRequest.Title), false)]
    [InlineData(nameof(TitleAdvancedSearchRequest.Author), false)]
    [InlineData(nameof(TitleAdvancedSearchRequest.Isbn), false)]
    [InlineData(nameof(TitleAdvancedSearchRequest.Issn), false)]
    [InlineData(nameof(TitleAdvancedSearchRequest.Publisher), false)]
    [InlineData(nameof(TitleAdvancedSearchRequest.Series), false)]
    [InlineData(nameof(TitleAdvancedSearchRequest.Tag), false)]
    [InlineData(nameof(TitleAdvancedSearchRequest.MaterialTypeId), false)]
    [InlineData(nameof(TitleAdvancedSearchRequest.DateAddedFrom), false)]
    public void Rule_025_5_only_a_field_of_a_copy_is_a_copy_condition(string field, bool copy)
    {
        var request = new TitleAdvancedSearchRequest();
        typeof(TitleAdvancedSearchRequest).GetProperty(field)!.SetValue(request, field == nameof(TitleAdvancedSearchRequest.DateAddedFrom) ? "2026-01-01" : "x");

        var search = Create(request);

        Assert.Equal(copy, search.HasCopyConditions);
        Assert.False(search.IsEmpty);
    }

    /// <summary>The check digit is not tested: 0376-458X has a wrong one, and a record may hold it.</summary>
    [Fact]
    public void Rule_048_5_the_issn_box_writes_each_whole_issn_in_the_stored_form_and_keeps_any_other_word_as_typed()
    {
        var search = Create(new TitleAdvancedSearchRequest { Issn = " 03764583 0376-4583 0376458x 0376 4583- 037-64583-1 " });

        Assert.Equal(
            ["0376-4583", "0376-4583", "0376-458X", "0376", "4583-", "037-64583-1"],
            Assert.Single(search.Texts).Words);
    }

    [Fact]
    public void A_missing_value_null_and_a_text_empty_after_trimming_are_not_filled()
    {
        var search = Create(new TitleAdvancedSearchRequest { Title = " ", Isbn = null, Series = " ", Tag = "", LanguageId = "  ", MaterialTypeId = "", CopyStatus = " ", DateAddedTo = "" });

        Assert.True(search.IsEmpty);
        Assert.False(search.HasCopyConditions);
    }

    public static TheoryData<string, TitleAdvancedSearchRequest> InvalidRequests => new()
    {
        { "status in capitals", new TitleAdvancedSearchRequest { CopyStatus = "Checked out" } },
        { "status of brief 027 that is not offered", new TitleAdvancedSearchRequest { CopyStatus = "available" } },
        { "date not YYYY-MM-DD", new TitleAdvancedSearchRequest { DateAddedFrom = "2026/12/01" } },
        { "date that does not exist", new TitleAdvancedSearchRequest { DateAddedTo = "2026-13-01" } },
    };

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public void Refuses_a_value_that_the_contract_does_not_allow_as_an_invalid_request(string name, TitleAdvancedSearchRequest request)
    {
        Assert.True(TitleAdvancedSearch.TryCreate(request, out _) == RequestErrorDefinitions.InvalidRequest, name);
    }

    [Theory]
    [InlineData(nameof(TitleAdvancedSearchRequest.Title))]
    [InlineData(nameof(TitleAdvancedSearchRequest.Isbn))]
    [InlineData(nameof(TitleAdvancedSearchRequest.Issn))]
    [InlineData(nameof(TitleAdvancedSearchRequest.CopySource))]
    [InlineData(nameof(TitleAdvancedSearchRequest.Series))]
    [InlineData(nameof(TitleAdvancedSearchRequest.Tag))]
    public void Refuses_a_text_of_more_than_100_characters_after_trimming_as_an_invalid_search(string field)
    {
        var property = typeof(TitleAdvancedSearchRequest).GetProperty(field)!;
        var longest = new TitleAdvancedSearchRequest();
        property.SetValue(longest, " " + new string('9', 100) + " ");
        var tooLong = new TitleAdvancedSearchRequest();
        property.SetValue(tooLong, new string('9', 101));

        Assert.Null(TitleAdvancedSearch.TryCreate(longest, out _));
        Assert.Same(TitleErrorDefinitions.InvalidSearch, TitleAdvancedSearch.TryCreate(tooLong, out _));
    }

    [Theory]
    [InlineData("chi")]
    [InlineData("eng")]
    [InlineData("may")]
    public void Rule_050_4_each_of_the_three_languages_alone_is_a_filled_search(string languageId)
    {
        var search = Create(new TitleAdvancedSearchRequest { LanguageId = languageId });

        Assert.Equal(languageId, search.LanguageId);
        Assert.False(search.IsEmpty);
        Assert.False(search.HasCopyConditions);
    }

    [Theory]
    [InlineData("jpn")]
    [InlineData("MAY")]
    [InlineData("Malay")]
    public void Rule_050_4_refuses_a_language_that_is_not_exactly_one_of_the_three_as_an_invalid_search(string languageId)
    {
        Assert.Same(
            TitleErrorDefinitions.InvalidSearch,
            TitleAdvancedSearch.TryCreate(new TitleAdvancedSearchRequest { LanguageId = languageId }, out var search));
        Assert.Null(search);
    }

    [Fact]
    public void Brief_032_the_entries_found_keep_the_language()
    {
        var search = Create(new TitleAdvancedSearchRequest { Tag = "拼音", LanguageId = "chi" });

        Assert.Equal("chi", search.WithListEntries([new TitleListCondition(TitleListField.Tag, [40])]).LanguageId);
    }

    [Fact]
    public void Refuses_a_date_added_from_after_its_to_as_an_invalid_date_range_and_accepts_the_same_day()
    {
        var error = TitleAdvancedSearch.TryCreate(new TitleAdvancedSearchRequest { DateAddedFrom = "2026-12-02", DateAddedTo = "2026-12-01" }, out _);

        Assert.Same(TitleErrorDefinitions.InvalidDateRange, error);
        Assert.Equal("titles.invalid_date_range", error!.Code);
        Assert.Null(TitleAdvancedSearch.TryCreate(new TitleAdvancedSearchRequest { DateAddedFrom = "2026-12-01", DateAddedTo = "2026-12-01" }, out _));
    }

    [Fact]
    public void Brief_032_the_entries_found_for_the_list_fields_keep_every_other_condition()
    {
        var search = Create(new TitleAdvancedSearchRequest { Title = "Prince", Tag = "拼音", CopyStatus = "lost" });

        var withEntries = search.WithListEntries([new TitleListCondition(TitleListField.Tag, [40, 41])]);

        Assert.Equal([40, 41], Assert.Single(withEntries.ListEntries).EntryIds);
        Assert.Same(search.Texts, withEntries.Texts);
        Assert.Same(search.ListTexts, withEntries.ListTexts);
        Assert.Equal(CopyStatusFilter.Lost, withEntries.CopyStatus);
    }

    private static TitleAdvancedSearch Create(TitleAdvancedSearchRequest request)
    {
        Assert.Null(TitleAdvancedSearch.TryCreate(request, out var search));
        return search!;
    }
}
