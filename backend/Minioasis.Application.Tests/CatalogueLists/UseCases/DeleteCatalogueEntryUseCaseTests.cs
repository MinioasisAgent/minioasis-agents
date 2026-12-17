using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Requests;
using Minioasis.Application.CatalogueLists.Responses;
using Minioasis.Application.CatalogueLists.UseCases;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.CatalogueLists.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.CatalogueLists.UseCases;

public sealed class DeleteCatalogueEntryUseCaseTests
{
    [Theory]
    [InlineData(CatalogueList.Publishers)]
    [InlineData(CatalogueList.Sources)]
    [InlineData(CatalogueList.Series)]
    [InlineData(CatalogueList.Tags)]
    public async Task Reads_the_entry_checks_its_use_then_deletes_it_once_when_it_belongs_to_the_list_and_is_unused(CatalogueList list)
    {
        var koha = new FakeCatalogueListKoha { ReadResult = new CatalogueEntryOfList(12, "Sunrise Press", list) };

        var result = await DeleteAsync(koha, new DeleteCatalogueEntryRequest(list, "12"));

        Assert.Equal(new CatalogueEntryDeletedResponse("12"), result.Value);
        Assert.Equal(["read 12", $"use {list} 12", "delete 12"], koha.Calls);
    }

    [Theory]
    [InlineData(CatalogueList.Publishers, "catalogue_lists.delete_publisher")]
    [InlineData(CatalogueList.Sources, "catalogue_lists.delete_source")]
    [InlineData(CatalogueList.Series, "catalogue_lists.delete_series")]
    [InlineData(CatalogueList.Tags, "catalogue_lists.delete_tag")]
    public async Task Brief_033_rule_3_an_entry_in_use_is_refused_with_its_name_in_koha_and_nothing_is_deleted(
        CatalogueList list,
        string operation)
    {
        var koha = new FakeCatalogueListKoha
        {
            ReadResult = new CatalogueEntryOfList(12, "現代詩叢", list),
            EntryUsed = true,
        };

        var result = await DeleteAsync(koha, new DeleteCatalogueEntryRequest(list, "12"));

        Assert.Equal("catalogue_lists.in_use", result.Error?.Definition.Code);
        Assert.Equal(operation, result.Error?.Operation);
        Assert.Equal("現代詩叢", result.Error?.Metadata["name"]);
        Assert.Equal(["read 12", $"use {list} 12"], koha.Calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("012")]
    [InlineData("-1")]
    [InlineData("2147483648")]
    [InlineData("x")]
    public async Task An_invalid_number_is_refused_without_calling_koha(string? id)
    {
        var koha = new FakeCatalogueListKoha();

        var result = await DeleteAsync(koha, new DeleteCatalogueEntryRequest(CatalogueList.Publishers, id));

        Assert.Equal("catalogue_lists.invalid_identifier", result.Error?.Definition.Code);
        Assert.Equal("catalogue_lists.delete_publisher", result.Error?.Operation);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Rule_4_an_entry_that_koha_does_not_have_is_not_found_and_nothing_is_deleted()
    {
        var koha = new FakeCatalogueListKoha { ReadResult = null };

        var result = await DeleteAsync(koha, new DeleteCatalogueEntryRequest(CatalogueList.Publishers, "12"));

        Assert.Equal("catalogue_lists.not_found", result.Error?.Definition.Code);
        Assert.Equal(["read 12"], koha.Calls);
    }

    [Theory]
    [InlineData(CatalogueList.Publishers, CatalogueList.Sources)]
    [InlineData(CatalogueList.Sources, CatalogueList.Publishers)]
    [InlineData(CatalogueList.Sources, null)]
    [InlineData(CatalogueList.Publishers, CatalogueList.Series)]
    [InlineData(CatalogueList.Sources, CatalogueList.Tags)]
    [InlineData(CatalogueList.Series, CatalogueList.Tags)]
    [InlineData(CatalogueList.Tags, CatalogueList.Series)]
    public async Task Rule_4_an_entry_of_another_type_is_not_found_and_nothing_is_deleted(CatalogueList route, CatalogueList? held)
    {
        var koha = new FakeCatalogueListKoha { ReadResult = new CatalogueEntryOfList(12, "Sunrise Press", held) };

        var result = await DeleteAsync(koha, new DeleteCatalogueEntryRequest(route, "12"));

        Assert.Equal("catalogue_lists.not_found", result.Error?.Definition.Code);
        Assert.Equal(["read 12"], koha.Calls);
    }

    [Fact]
    public async Task Rule_4_kohas_404_on_the_delete_is_not_found()
    {
        var koha = new FakeCatalogueListKoha { DeleteFindsEntry = false };

        var result = await DeleteAsync(koha, new DeleteCatalogueEntryRequest(CatalogueList.Publishers, "12"));

        Assert.Equal("catalogue_lists.not_found", result.Error?.Definition.Code);
    }

    private static Task<ApplicationResult<CatalogueEntryDeletedResponse>> DeleteAsync(
        FakeCatalogueListKoha koha,
        DeleteCatalogueEntryRequest request) =>
        new DeleteCatalogueEntryUseCase(koha, koha, koha).ExecuteAsync(request, TestContext.Current.CancellationToken);
}
