using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Outcomes;
using Minioasis.Application.CatalogueLists.Requests;
using Minioasis.Application.CatalogueLists.Responses;
using Minioasis.Application.CatalogueLists.Results;
using Minioasis.Application.CatalogueLists.UseCases;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.CatalogueLists.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.CatalogueLists.UseCases;

public sealed class DeleteCatalogueEntryUseCaseTests
{
    [Fact]
    public async Task Reads_the_entry_then_deletes_it_once_when_it_belongs_to_the_list_that_the_route_names()
    {
        var koha = new FakeCatalogueListKoha { ReadResult = ReadCatalogueEntryGatewayResult.Found(CatalogueList.Sources) };

        var result = await DeleteAsync(koha, new DeleteCatalogueEntryRequest(CatalogueList.Sources, "12"));

        Assert.Equal(new CatalogueEntryDeletedResponse("12"), result.Value);
        Assert.Equal(["read 12", "delete 12"], koha.Calls);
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
        var koha = new FakeCatalogueListKoha { ReadResult = ReadCatalogueEntryGatewayResult.Failed(ReadCatalogueEntryOutcome.NotFound) };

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
    public async Task Rule_4_an_entry_of_another_type_is_not_found_and_nothing_is_deleted(CatalogueList route, CatalogueList? held)
    {
        var koha = new FakeCatalogueListKoha { ReadResult = ReadCatalogueEntryGatewayResult.Found(held) };

        var result = await DeleteAsync(koha, new DeleteCatalogueEntryRequest(route, "12"));

        Assert.Equal("catalogue_lists.not_found", result.Error?.Definition.Code);
        Assert.Equal(["read 12"], koha.Calls);
    }

    [Fact]
    public async Task Rule_4_kohas_404_on_the_delete_is_not_found()
    {
        var koha = new FakeCatalogueListKoha { DeleteResult = DeleteCatalogueEntryOutcome.NotFound };

        var result = await DeleteAsync(koha, new DeleteCatalogueEntryRequest(CatalogueList.Publishers, "12"));

        Assert.Equal("catalogue_lists.not_found", result.Error?.Definition.Code);
    }

    [Theory]
    [InlineData(ReadCatalogueEntryOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ReadCatalogueEntryOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ReadCatalogueEntryOutcome.Unavailable, "koha.unavailable")]
    public async Task A_failed_read_is_reported_and_nothing_is_deleted(ReadCatalogueEntryOutcome outcome, string code)
    {
        var koha = new FakeCatalogueListKoha { ReadResult = ReadCatalogueEntryGatewayResult.Failed(outcome) };

        var result = await DeleteAsync(koha, new DeleteCatalogueEntryRequest(CatalogueList.Publishers, "12"));

        Assert.Equal(code, result.Error?.Definition.Code);
        Assert.Equal(["read 12"], koha.Calls);
    }

    [Theory]
    [InlineData(DeleteCatalogueEntryOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(DeleteCatalogueEntryOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(DeleteCatalogueEntryOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_7_a_failed_delete_is_reported_and_never_sent_again(DeleteCatalogueEntryOutcome outcome, string code)
    {
        var koha = new FakeCatalogueListKoha { ReadResult = ReadCatalogueEntryGatewayResult.Found(CatalogueList.Sources), DeleteResult = outcome };

        var result = await DeleteAsync(koha, new DeleteCatalogueEntryRequest(CatalogueList.Sources, "12"));

        Assert.Equal(code, result.Error?.Definition.Code);
        Assert.Equal("catalogue_lists.delete_source", result.Error?.Operation);
        Assert.Equal(["read 12", "delete 12"], koha.Calls);
    }

    private static Task<ApplicationResult<CatalogueEntryDeletedResponse>> DeleteAsync(
        FakeCatalogueListKoha koha,
        DeleteCatalogueEntryRequest request) =>
        new DeleteCatalogueEntryUseCase(koha).ExecuteAsync(request, TestContext.Current.CancellationToken);
}
