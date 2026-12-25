using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Titles.TestDoubles;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using Xunit;

namespace Minioasis.Application.Tests.Titles.UseCases;

public sealed class AddTitleUseCaseTests
{
    [Fact]
    public async Task Reads_the_material_types_and_the_entries_once_then_sends_the_checked_title_once_and_returns_its_number()
    {
        var koha = new FakeTitleKoha();

        var result = await AddAsync(koha, TitleRequests.Complete);

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal(new TitleCreatedResponse("42"), result.Value);
        Assert.Equal(["listMaterialTypes", "readEntries 6,31,41,40", "addTitle"], koha.Calls);
        var sent = koha.SentTitle!;
        Assert.Equal(("9789570812343", "0376-4583", "6", "31"), (sent.Isbn, sent.Issn, sent.PublisherId, sent.SeriesId));
        Assert.Equal(["chi", "eng"], sent.LanguageIds);
        Assert.Equal(["41", "40"], sent.TagIds);
    }

    [Fact]
    public async Task Rule_032_1_a_title_without_an_isbn_is_sent_without_one()
    {
        var koha = new FakeTitleKoha();

        var result = await AddAsync(koha, TitleRequests.Complete with
        {
            NoIsbn = true
        });

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Null(koha.SentTitle!.Isbn);
    }

    [Fact]
    public async Task Rule_032_1_a_missing_isbn_is_refused_without_calling_koha()
    {
        var koha = new FakeTitleKoha();

        var result = await AddAsync(koha, TitleRequests.Complete with
        {
            Isbn = null
        });

        AssertError(result, TitleErrorDefinitions.IsbnRequired);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Rule_032_7_a_title_without_an_author_is_sent_without_one()
    {
        var koha = new FakeTitleKoha();

        var result = await AddAsync(koha, TitleRequests.Complete with
        {
            NoAuthor = true
        });

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Null(koha.SentTitle!.Author);
    }

    [Fact]
    public async Task Rule_032_7_a_missing_author_is_refused_without_calling_koha()
    {
        var koha = new FakeTitleKoha();

        var result = await AddAsync(koha, TitleRequests.Complete with
        {
            Author = null
        });

        AssertError(result, TitleErrorDefinitions.AuthorRequired);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Rule_032_3_a_title_without_a_publisher_a_series_or_tags_reads_no_entries()
    {
        var koha = new FakeTitleKoha();

        var result = await AddAsync(koha, TitleRequests.Minimal with
        {
            PublisherId = "  ",
            SeriesId = "",
            TagIds = [],
        });

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal(["listMaterialTypes", "addTitle"], koha.Calls);
        Assert.Null(koha.SentTitle!.PublisherId);
    }

    public static TheoryData<string, AddTitleRequest, ApplicationErrorDefinition> RefusedEntries => new()
    {
        { "publisher unknown", TitleRequests.Complete with { PublisherId = "99" }, TitleErrorDefinitions.InvalidPublisher },
        { "publisher of another list", TitleRequests.Complete with { PublisherId = "8" }, TitleErrorDefinitions.InvalidPublisher },
        { "publisher of no list", TitleRequests.Complete with { PublisherId = "50" }, TitleErrorDefinitions.InvalidPublisher },
        { "publisher by name", TitleRequests.Complete with { PublisherId = "聯經" }, TitleErrorDefinitions.InvalidPublisher },
        { "publisher with a leading zero", TitleRequests.Complete with { PublisherId = "06" }, TitleErrorDefinitions.InvalidPublisher },
        { "series unknown", TitleRequests.Complete with { SeriesId = "99" }, TitleErrorDefinitions.InvalidSeries },
        { "series of another list", TitleRequests.Complete with { SeriesId = "40" }, TitleErrorDefinitions.InvalidSeries },
        { "tag unknown", TitleRequests.Complete with { TagIds = ["40", "99"] }, TitleErrorDefinitions.InvalidTag },
        { "tag of another list", TitleRequests.Complete with { TagIds = ["31"] }, TitleErrorDefinitions.InvalidTag },
        { "publisher before series and tag", TitleRequests.Complete with { PublisherId = "99", SeriesId = "99", TagIds = ["99"] }, TitleErrorDefinitions.InvalidPublisher },
        { "series before tag", TitleRequests.Complete with { SeriesId = "99", TagIds = ["99"] }, TitleErrorDefinitions.InvalidSeries },
    };

    [Theory]
    [MemberData(nameof(RefusedEntries))]
    public async Task Rule_032_3_a_value_that_is_not_an_entry_of_its_own_list_is_refused_without_a_write(
        string name,
        AddTitleRequest request,
        ApplicationErrorDefinition expected)
    {
        var koha = new FakeTitleKoha();

        var result = await AddAsync(koha, request);

        Assert.True(result.Error?.Definition == expected, name);
        Assert.DoesNotContain("addTitle", koha.Calls);
        Assert.Single(koha.Calls, call => call.StartsWith("readEntries", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Rule_013_2_an_invalid_field_is_refused_without_calling_koha()
    {
        var koha = new FakeTitleKoha();

        var result = await AddAsync(koha, TitleRequests.Minimal with
        {
            Title = " "
        });

        AssertError(result, TitleErrorDefinitions.InvalidTitle);
        Assert.Empty(koha.Calls);
    }

    [Theory]
    [InlineData("NOPE")]
    [InlineData("bk")]
    public async Task Rule_013_5_a_material_type_that_koha_does_not_hold_exactly_is_refused_without_a_write(string materialTypeId)
    {
        var koha = new FakeTitleKoha();

        var result = await AddAsync(koha, TitleRequests.Minimal with
        {
            MaterialTypeId = materialTypeId
        });

        AssertError(result, TitleErrorDefinitions.InvalidMaterialType);
        Assert.DoesNotContain("addTitle", koha.Calls);
    }

    [Theory]
    [InlineData("jpn")]
    [InlineData("CHI")]
    [InlineData("Malay")]
    public async Task Rule_050_2_a_language_that_is_not_exactly_one_of_the_three_is_refused_without_calling_koha(string languageId)
    {
        var koha = new FakeTitleKoha();

        var result = await AddAsync(koha, TitleRequests.Minimal with
        {
            LanguageIds = ["chi", languageId]
        });

        AssertError(result, TitleErrorDefinitions.InvalidLanguage);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Rule_050_2_each_of_the_three_languages_is_accepted_and_sent_in_the_order_chosen()
    {
        var koha = new FakeTitleKoha();

        var result = await AddAsync(koha, TitleRequests.Minimal with
        {
            LanguageIds = ["may", "chi", "eng"]
        });

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal(["may", "chi", "eng"], koha.SentTitle!.LanguageIds);
    }

    [Fact]
    public async Task Rule_032_2_a_title_without_a_language_is_refused_without_calling_koha()
    {
        var koha = new FakeTitleKoha();

        var result = await AddAsync(koha, TitleRequests.Minimal with
        {
            LanguageIds = []
        });

        AssertError(result, TitleErrorDefinitions.InvalidLanguage);
        Assert.Empty(koha.Calls);
    }

    private static Task<ApplicationResult<TitleCreatedResponse>> AddAsync(FakeTitleKoha koha, AddTitleRequest request) =>
        new AddTitleUseCase(koha, koha, koha).ExecuteAsync(request, TestContext.Current.CancellationToken);

    private static void AssertError(ApplicationResult<TitleCreatedResponse> result, ApplicationErrorDefinition expected)
    {
        Assert.False(result.IsSuccess);
        Assert.Same(expected, result.Error.Definition);
    }
}
