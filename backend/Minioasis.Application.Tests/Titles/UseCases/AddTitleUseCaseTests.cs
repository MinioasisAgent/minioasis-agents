using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Requests;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Titles.TestDoubles;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.Results;
using Minioasis.Application.Titles.UseCases;
using Xunit;

namespace Minioasis.Application.Tests.Titles.UseCases;

public sealed class AddTitleUseCaseTests
{
    [Fact]
    public async Task Reads_the_two_lists_and_the_entries_once_then_sends_the_checked_title_once_and_returns_its_number()
    {
        var koha = new FakeTitleKoha();

        var result = await AddAsync(koha, TitleRequests.Complete);

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal(new TitleCreatedResponse("42"), result.Value);
        Assert.Equal(["listMaterialTypes", "listLanguages", "readEntries 6,31,41,40", "addTitle"], koha.Calls);
        var sent = koha.SentTitle!;
        Assert.Equal(("9789570812345", "6", "31"), (sent.Isbn, sent.PublisherId, sent.SeriesId));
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
            Isbn = SubmittedField.Absent
        });

        AssertError(result, TitleErrorDefinitions.IsbnRequired);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Rule_032_3_a_title_without_a_publisher_a_series_or_tags_reads_no_entries()
    {
        var koha = new FakeTitleKoha();

        var result = await AddAsync(koha, TitleRequests.Minimal with
        {
            PublisherId = SubmittedField.Of("  "),
            SeriesId = SubmittedField.Of(""),
            TagIds = SubmittedTextList.Of([]),
        });

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal(["listMaterialTypes", "listLanguages", "addTitle"], koha.Calls);
        Assert.Null(koha.SentTitle!.PublisherId);
    }

    public static TheoryData<string, AddTitleRequest, ApplicationErrorDefinition> RefusedEntries => new()
    {
        { "publisher unknown", TitleRequests.Complete with { PublisherId = SubmittedField.Of("99") }, TitleErrorDefinitions.InvalidPublisher },
        { "publisher of another list", TitleRequests.Complete with { PublisherId = SubmittedField.Of("8") }, TitleErrorDefinitions.InvalidPublisher },
        { "publisher of no list", TitleRequests.Complete with { PublisherId = SubmittedField.Of("50") }, TitleErrorDefinitions.InvalidPublisher },
        { "publisher by name", TitleRequests.Complete with { PublisherId = SubmittedField.Of("聯經") }, TitleErrorDefinitions.InvalidPublisher },
        { "publisher with a leading zero", TitleRequests.Complete with { PublisherId = SubmittedField.Of("06") }, TitleErrorDefinitions.InvalidPublisher },
        { "series unknown", TitleRequests.Complete with { SeriesId = SubmittedField.Of("99") }, TitleErrorDefinitions.InvalidSeries },
        { "series of another list", TitleRequests.Complete with { SeriesId = SubmittedField.Of("40") }, TitleErrorDefinitions.InvalidSeries },
        { "tag unknown", TitleRequests.Complete with { TagIds = SubmittedTextList.Of(["40", "99"]) }, TitleErrorDefinitions.InvalidTag },
        { "tag of another list", TitleRequests.Complete with { TagIds = SubmittedTextList.Of(["31"]) }, TitleErrorDefinitions.InvalidTag },
        { "publisher before series and tag", TitleRequests.Complete with { PublisherId = SubmittedField.Of("99"), SeriesId = SubmittedField.Of("99"), TagIds = SubmittedTextList.Of(["99"]) }, TitleErrorDefinitions.InvalidPublisher },
        { "series before tag", TitleRequests.Complete with { SeriesId = SubmittedField.Of("99"), TagIds = SubmittedTextList.Of(["99"]) }, TitleErrorDefinitions.InvalidSeries },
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
        Assert.Equal("titles.add", result.Error!.Operation);
        Assert.DoesNotContain("addTitle", koha.Calls);
        Assert.Single(koha.Calls, call => call.StartsWith("readEntries", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_032_3_a_failed_read_of_the_entries_is_reported_without_a_write(ListOutcome outcome, string code)
    {
        var koha = new FakeTitleKoha { CatalogueListFailure = outcome };

        var result = await AddAsync(koha, TitleRequests.Complete);

        Assert.Equal(code, result.Error?.Definition.Code);
        Assert.DoesNotContain("addTitle", koha.Calls);
    }

    [Fact]
    public async Task Rule_013_2_an_invalid_field_is_refused_without_calling_koha()
    {
        var koha = new FakeTitleKoha();

        var result = await AddAsync(koha, TitleRequests.Minimal with
        {
            Title = SubmittedField.Of(" ")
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
            MaterialTypeId = SubmittedField.Of(materialTypeId)
        });

        AssertError(result, TitleErrorDefinitions.InvalidMaterialType);
        Assert.DoesNotContain("addTitle", koha.Calls);
    }

    [Theory]
    [InlineData("xx")]
    [InlineData("CHI")]
    public async Task Rules_013_5_and_032_2_a_language_that_koha_does_not_hold_exactly_is_refused_without_a_write(string languageId)
    {
        var koha = new FakeTitleKoha();

        var result = await AddAsync(koha, TitleRequests.Minimal with
        {
            LanguageIds = SubmittedTextList.Of(["chi", languageId])
        });

        AssertError(result, TitleErrorDefinitions.InvalidLanguage);
        Assert.DoesNotContain("addTitle", koha.Calls);
    }

    [Fact]
    public async Task Rule_013_5_a_title_without_a_language_needs_no_language_in_the_list()
    {
        var koha = new FakeTitleKoha { Languages = ListGatewayResult<CatalogueValue>.Listed([]) };

        var result = await AddAsync(koha, TitleRequests.Minimal);

        Assert.True(result.IsSuccess);
        Assert.Empty(koha.SentTitle!.LanguageIds);
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListOutcome.Unavailable, "koha.unavailable")]
    public async Task A_failed_read_of_either_list_stops_before_the_write(ListOutcome outcome, string code)
    {
        var materialTypesDown = new FakeTitleKoha { MaterialTypes = ListGatewayResult<CatalogueValue>.Failed(outcome) };
        var languagesDown = new FakeTitleKoha { Languages = ListGatewayResult<CatalogueValue>.Failed(outcome) };

        var first = await AddAsync(materialTypesDown, TitleRequests.Complete);
        var second = await AddAsync(languagesDown, TitleRequests.Complete);

        Assert.Equal((code, code), (first.Error?.Definition.Code, second.Error?.Definition.Code));
        Assert.Equal(["listMaterialTypes"], materialTypesDown.Calls);
        Assert.Equal(["listMaterialTypes", "listLanguages"], languagesDown.Calls);
    }

    [Theory]
    [InlineData(AddTitleOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(AddTitleOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(AddTitleOutcome.Unavailable, "koha.unavailable")]
    public async Task Rules_013_9_and_10_a_failed_write_is_reported_and_never_sent_again(AddTitleOutcome outcome, string code)
    {
        var koha = new FakeTitleKoha { AddTitleResult = AddTitleGatewayResult.Failed(outcome) };

        var result = await AddAsync(koha, TitleRequests.Complete);

        Assert.Equal(code, result.Error?.Definition.Code);
        Assert.Equal("titles.add", result.Error?.Operation);
        Assert.Single(koha.Calls, call => call == "addTitle");
    }

    private static Task<ApplicationResult<TitleCreatedResponse>> AddAsync(FakeTitleKoha koha, AddTitleRequest request) =>
        new AddTitleUseCase(koha, koha, koha, koha).ExecuteAsync(request, TestContext.Current.CancellationToken);

    private static void AssertError(ApplicationResult<TitleCreatedResponse> result, ApplicationErrorDefinition expected)
    {
        Assert.False(result.IsSuccess);
        Assert.Same(expected, result.Error.Definition);
        Assert.Equal("titles.add", result.Error.Operation);
    }
}
