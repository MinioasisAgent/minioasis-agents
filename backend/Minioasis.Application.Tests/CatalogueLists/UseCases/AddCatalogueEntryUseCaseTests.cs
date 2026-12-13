using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Outcomes;
using Minioasis.Application.CatalogueLists.Requests;
using Minioasis.Application.CatalogueLists.Responses;
using Minioasis.Application.CatalogueLists.Results;
using Minioasis.Application.CatalogueLists.UseCases;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.CatalogueLists.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.CatalogueLists.UseCases;

public sealed class AddCatalogueEntryUseCaseTests
{
    [Fact]
    public async Task Reads_the_entries_of_the_same_name_then_sends_the_trimmed_name_once_and_returns_the_new_entry()
    {
        var koha = new FakeCatalogueListKoha { AddResult = AddCatalogueEntryGatewayResult.Added(12) };

        var result = await AddAsync(koha, new AddCatalogueEntryRequest(CatalogueList.Sources, " \t誠品書店　"));

        Assert.Equal(new CatalogueEntryResponse("12", "誠品書店"), result.Value);
        Assert.Equal(["find Sources 誠品書店", "add Sources 誠品書店"], koha.Calls);
    }

    [Theory]
    [InlineData(CatalogueList.Series, "catalogue_lists.add_series")]
    [InlineData(CatalogueList.Tags, "catalogue_lists.add_tag")]
    public async Task Brief_032_a_series_or_a_tag_is_added_to_its_own_list_with_its_own_operation_name(CatalogueList list, string operation)
    {
        var koha = new FakeCatalogueListKoha { FindResult = ListGatewayResult<CatalogueEntry>.Listed([new(3, "拼音")]) };

        var added = await AddAsync(new FakeCatalogueListKoha(), new AddCatalogueEntryRequest(list, " 拼音 "));
        var refused = await AddAsync(koha, new AddCatalogueEntryRequest(list, "拼音"));

        Assert.Equal(new CatalogueEntryResponse("12", "拼音"), added.Value);
        Assert.Equal(("catalogue_lists.name_in_use", operation), (refused.Error?.Definition.Code, refused.Error?.Operation));
        Assert.Equal([$"find {list} 拼音"], koha.Calls);
    }

    [Fact]
    public async Task Rule_2_a_name_of_255_characters_after_trimming_is_accepted()
    {
        var koha = new FakeCatalogueListKoha();

        var result = await AddAsync(koha, new AddCatalogueEntryRequest(CatalogueList.Publishers, $" {new string('n', 255)} "));

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
    }

    [Theory]
    [InlineData(null, "catalogue_lists.invalid_request")]
    [InlineData("", "catalogue_lists.invalid_name")]
    [InlineData(" \t　", "catalogue_lists.invalid_name")]
    [InlineData("256", "catalogue_lists.invalid_name")]
    public async Task Rule_2_an_invalid_name_is_refused_without_calling_koha(string? name, string code)
    {
        var koha = new FakeCatalogueListKoha();

        var result = await AddAsync(
            koha,
            new AddCatalogueEntryRequest(CatalogueList.Publishers, name == "256" ? new string('n', 256) : name));

        Assert.Equal(code, result.Error?.Definition.Code);
        Assert.Equal("catalogue_lists.add_publisher", result.Error?.Operation);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Rule_3_a_name_that_the_list_holds_in_another_letter_case_is_refused_with_the_name_and_nothing_is_written()
    {
        var koha = new FakeCatalogueListKoha
        {
            FindResult = ListGatewayResult<CatalogueEntry>.Listed([new(12, "Sunrise Press")]),
        };

        var result = await AddAsync(koha, new AddCatalogueEntryRequest(CatalogueList.Publishers, " SUNRISE press "));

        Assert.Equal("catalogue_lists.name_in_use", result.Error?.Definition.Code);
        Assert.Equal(new Dictionary<string, string> { ["name"] = "SUNRISE press" }, result.Error?.Metadata);
        Assert.Equal(["find Publishers SUNRISE press"], koha.Calls);
    }

    [Fact]
    public async Task Rule_3_an_entry_that_koha_returns_with_a_name_that_differs_by_more_than_letter_case_does_not_count()
    {
        var koha = new FakeCatalogueListKoha
        {
            FindResult = ListGatewayResult<CatalogueEntry>.Listed([new(12, "Café")]),
        };

        var result = await AddAsync(koha, new AddCatalogueEntryRequest(CatalogueList.Publishers, "Cafe"));

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Contains("add Publishers Cafe", koha.Calls);
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_3_a_failed_read_is_reported_and_nothing_is_written(ListOutcome outcome, string code)
    {
        var koha = new FakeCatalogueListKoha { FindResult = ListGatewayResult<CatalogueEntry>.Failed(outcome) };

        var result = await AddAsync(koha, new AddCatalogueEntryRequest(CatalogueList.Sources, "Book Fair"));

        Assert.Equal(code, result.Error?.Definition.Code);
        Assert.Equal(["find Sources Book Fair"], koha.Calls);
    }

    [Theory]
    [InlineData(AddCatalogueEntryOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(AddCatalogueEntryOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(AddCatalogueEntryOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_7_a_failed_write_is_reported_and_never_sent_again(AddCatalogueEntryOutcome outcome, string code)
    {
        var koha = new FakeCatalogueListKoha { AddResult = AddCatalogueEntryGatewayResult.Failed(outcome) };

        var result = await AddAsync(koha, new AddCatalogueEntryRequest(CatalogueList.Sources, "Book Fair"));

        Assert.Equal(code, result.Error?.Definition.Code);
        Assert.Equal("catalogue_lists.add_source", result.Error?.Operation);
        Assert.Single(koha.Calls, call => call.StartsWith("add ", StringComparison.Ordinal));
    }

    private static Task<ApplicationResult<CatalogueEntryResponse>> AddAsync(
        FakeCatalogueListKoha koha,
        AddCatalogueEntryRequest request) =>
        new AddCatalogueEntryUseCase(koha, koha).ExecuteAsync(request, TestContext.Current.CancellationToken);
}
