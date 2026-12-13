using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Requests;
using Minioasis.Application.CatalogueLists.Responses;
using Minioasis.Application.CatalogueLists.Results;
using Minioasis.Application.CatalogueLists.UseCases;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.CatalogueLists.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.CatalogueLists.UseCases;

public sealed class SearchCatalogueListUseCaseTests
{
    [Fact]
    public async Task Returns_the_page_of_entries_and_the_total_of_the_list_that_the_route_names()
    {
        var koha = new FakeCatalogueListKoha
        {
            SearchResult = SearchCatalogueListGatewayResult.Listed(42, [new(12, "Sunrise Press"), new(7, "聯經")]),
        };

        var result = await SearchAsync(koha, new SearchCatalogueListRequest(CatalogueList.Sources, "", 3, 20));

        Assert.Equal(42, result.Value!.Total);
        Assert.Equal([new CatalogueEntryResponse("12", "Sunrise Press"), new CatalogueEntryResponse("7", "聯經")], result.Value.Entries);
        Assert.Equal(["search Sources"], koha.Calls);
        Assert.Equal((3, 20), (koha.Page!.Number, koha.Page.Size));
        Assert.Empty(koha.Search!.Words);
    }

    [Theory]
    [InlineData(CatalogueList.Series, "catalogue_lists.search_series")]
    [InlineData(CatalogueList.Tags, "catalogue_lists.search_tags")]
    public async Task Brief_032_a_series_or_a_tag_search_reads_its_own_list_with_its_own_operation_name(CatalogueList list, string operation)
    {
        var koha = new FakeCatalogueListKoha();

        var refused = await SearchAsync(koha, new SearchCatalogueListRequest(list, "", 0, 20));
        await SearchAsync(koha, new SearchCatalogueListRequest(list, "poets", 1, 20));

        Assert.Equal(operation, refused.Error?.Operation);
        Assert.Equal([$"search {list}"], koha.Calls);
    }

    [Fact]
    public async Task Rule_1_the_text_is_trimmed_and_split_into_words_at_white_space()
    {
        var koha = new FakeCatalogueListKoha();

        await SearchAsync(koha, new SearchCatalogueListRequest(CatalogueList.Publishers, "  sun\t 出版　press ", 1, 20));

        Assert.Equal(["sun", "出版", "press"], koha.Search!.Words);
    }

    [Fact]
    public async Task Rule_1_a_text_of_100_characters_after_trimming_is_accepted()
    {
        var koha = new FakeCatalogueListKoha();

        var result = await SearchAsync(koha, new SearchCatalogueListRequest(CatalogueList.Publishers, $" {new string('a', 100)} ", 1, 20));

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
    }

    [Theory]
    [InlineData(null, 1, 20, "catalogue_lists.invalid_request")]
    [InlineData("", 1, 20, "catalogue_lists.invalid_search", 101)]
    [InlineData("", 0, 20, "catalogue_lists.invalid_page")]
    [InlineData("", 1, 0, "catalogue_lists.invalid_page")]
    [InlineData("", 1, 101, "catalogue_lists.invalid_page")]
    public async Task Rule_1_an_invalid_request_is_refused_without_calling_koha(
        string? text,
        int page,
        int pageSize,
        string code,
        int length = 0)
    {
        var koha = new FakeCatalogueListKoha();

        var result = await SearchAsync(
            koha,
            new SearchCatalogueListRequest(CatalogueList.Sources, length > 0 ? new string('a', length) : text, page, pageSize));

        Assert.Equal(code, result.Error?.Definition.Code);
        Assert.Equal("catalogue_lists.search_sources", result.Error?.Operation);
        Assert.Empty(koha.Calls);
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListOutcome.Unavailable, "koha.unavailable")]
    public async Task A_failed_read_is_reported_as_in_brief_001(ListOutcome outcome, string code)
    {
        var koha = new FakeCatalogueListKoha { SearchResult = SearchCatalogueListGatewayResult.Failed(outcome) };

        var result = await SearchAsync(koha, new SearchCatalogueListRequest(CatalogueList.Publishers, "sun", 1, 20));

        Assert.Equal(code, result.Error?.Definition.Code);
        Assert.Equal("catalogue_lists.search_publishers", result.Error?.Operation);
    }

    private static Task<ApplicationResult<CatalogueListPageResponse>> SearchAsync(
        FakeCatalogueListKoha koha,
        SearchCatalogueListRequest request) =>
        new SearchCatalogueListUseCase(koha).ExecuteAsync(request, TestContext.Current.CancellationToken);
}
