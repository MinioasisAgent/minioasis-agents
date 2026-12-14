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

public sealed class RenameCatalogueEntryUseCaseTests
{
    [Theory]
    [InlineData(CatalogueList.Publishers)]
    [InlineData(CatalogueList.Sources)]
    [InlineData(CatalogueList.Series)]
    [InlineData(CatalogueList.Tags)]
    public async Task Reads_the_entry_and_the_entries_of_the_new_name_then_sends_the_trimmed_name_once(CatalogueList list)
    {
        var koha = new FakeCatalogueListKoha { ReadResult = ReadCatalogueEntryGatewayResult.Found(list, "Old Name") };

        var result = await RenameAsync(koha, new RenameCatalogueEntryRequest(list, "12", " \t現代詩叢　"));

        Assert.Equal(new CatalogueEntryResponse("12", "現代詩叢"), result.Value);
        Assert.Equal(["read 12", $"find {list} 現代詩叢", "rename 12 現代詩叢"], koha.Calls);
    }

    [Theory]
    [InlineData(CatalogueList.Publishers, "catalogue_lists.rename_publisher")]
    [InlineData(CatalogueList.Sources, "catalogue_lists.rename_source")]
    [InlineData(CatalogueList.Series, "catalogue_lists.rename_series")]
    [InlineData(CatalogueList.Tags, "catalogue_lists.rename_tag")]
    public async Task Rule_2_a_name_that_another_entry_of_the_list_holds_in_any_letter_case_is_refused_and_nothing_is_written(
        CatalogueList list,
        string operation)
    {
        var koha = new FakeCatalogueListKoha
        {
            ReadResult = ReadCatalogueEntryGatewayResult.Found(list, "Old Name"),
            FindResult = ListGatewayResult<CatalogueEntry>.Listed([new(13, "Sunrise Press")]),
        };

        var result = await RenameAsync(koha, new RenameCatalogueEntryRequest(list, "12", " SUNRISE press "));

        Assert.Equal("catalogue_lists.name_in_use", result.Error?.Definition.Code);
        Assert.Equal(operation, result.Error?.Operation);
        Assert.Equal("SUNRISE press", result.Error?.Metadata["name"]);
        Assert.Equal(["read 12", $"find {list} SUNRISE press"], koha.Calls);
    }

    [Fact]
    public async Task Rule_2_the_entrys_own_name_in_another_letter_case_is_allowed()
    {
        var koha = new FakeCatalogueListKoha
        {
            ReadResult = ReadCatalogueEntryGatewayResult.Found(CatalogueList.Publishers, "sunrise press"),
            FindResult = ListGatewayResult<CatalogueEntry>.Listed([new(12, "sunrise press")]),
        };

        var result = await RenameAsync(koha, new RenameCatalogueEntryRequest(CatalogueList.Publishers, "12", "Sunrise Press"));

        Assert.Equal(new CatalogueEntryResponse("12", "Sunrise Press"), result.Value);
        Assert.Equal(["read 12", "find Publishers Sunrise Press", "rename 12 Sunrise Press"], koha.Calls);
    }

    [Fact]
    public async Task Rule_2_another_entry_that_koha_finds_with_a_name_that_differs_beyond_letter_case_does_not_refuse_the_name()
    {
        var koha = new FakeCatalogueListKoha
        {
            FindResult = ListGatewayResult<CatalogueEntry>.Listed([new(13, "Sunrise Préss")]),
        };

        var result = await RenameAsync(koha, new RenameCatalogueEntryRequest(CatalogueList.Publishers, "12", "Sunrise Press"));

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
    }

    [Fact]
    public async Task Rule_1_a_name_of_255_characters_after_trimming_is_accepted()
    {
        var koha = new FakeCatalogueListKoha();

        var result = await RenameAsync(koha, new RenameCatalogueEntryRequest(CatalogueList.Publishers, "12", $" {new string('n', 255)} "));

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
    }

    [Theory]
    [InlineData("12", null, "catalogue_lists.invalid_request")]
    [InlineData("12", "", "catalogue_lists.invalid_name")]
    [InlineData("12", " \t　", "catalogue_lists.invalid_name")]
    [InlineData("12", "256", "catalogue_lists.invalid_name")]
    [InlineData("0", "A", "catalogue_lists.invalid_identifier")]
    [InlineData("012", "A", "catalogue_lists.invalid_identifier")]
    [InlineData("x", "A", "catalogue_lists.invalid_identifier")]
    [InlineData(null, "A", "catalogue_lists.invalid_identifier")]
    public async Task Rule_1_an_invalid_number_or_name_is_refused_without_calling_koha(string? id, string? name, string code)
    {
        var koha = new FakeCatalogueListKoha();

        var result = await RenameAsync(
            koha,
            new RenameCatalogueEntryRequest(CatalogueList.Series, id, name == "256" ? new string('n', 256) : name));

        Assert.Equal(code, result.Error?.Definition.Code);
        Assert.Equal("catalogue_lists.rename_series", result.Error?.Operation);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task An_entry_that_koha_does_not_have_is_not_found_and_nothing_is_written()
    {
        var koha = new FakeCatalogueListKoha { ReadResult = ReadCatalogueEntryGatewayResult.Failed(ReadCatalogueEntryOutcome.NotFound) };

        var result = await RenameAsync(koha, new RenameCatalogueEntryRequest(CatalogueList.Publishers, "12", "A"));

        Assert.Equal("catalogue_lists.not_found", result.Error?.Definition.Code);
        Assert.Equal(["read 12"], koha.Calls);
    }

    [Theory]
    [InlineData(CatalogueList.Publishers, CatalogueList.Sources)]
    [InlineData(CatalogueList.Series, CatalogueList.Tags)]
    [InlineData(CatalogueList.Tags, null)]
    public async Task An_entry_of_another_list_is_not_found_and_nothing_is_written(CatalogueList route, CatalogueList? held)
    {
        var koha = new FakeCatalogueListKoha { ReadResult = ReadCatalogueEntryGatewayResult.Found(held, "A") };

        var result = await RenameAsync(koha, new RenameCatalogueEntryRequest(route, "12", "B"));

        Assert.Equal("catalogue_lists.not_found", result.Error?.Definition.Code);
        Assert.Equal(["read 12"], koha.Calls);
    }

    [Fact]
    public async Task Kohas_404_on_the_write_is_not_found()
    {
        var koha = new FakeCatalogueListKoha { RenameResult = RenameCatalogueEntryOutcome.NotFound };

        var result = await RenameAsync(koha, new RenameCatalogueEntryRequest(CatalogueList.Publishers, "12", "A"));

        Assert.Equal("catalogue_lists.not_found", result.Error?.Definition.Code);
    }

    [Theory]
    [InlineData(ReadCatalogueEntryOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ReadCatalogueEntryOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ReadCatalogueEntryOutcome.Unavailable, "koha.unavailable")]
    public async Task A_failed_read_of_the_entry_is_reported_and_nothing_is_written(ReadCatalogueEntryOutcome outcome, string code)
    {
        var koha = new FakeCatalogueListKoha { ReadResult = ReadCatalogueEntryGatewayResult.Failed(outcome) };

        var result = await RenameAsync(koha, new RenameCatalogueEntryRequest(CatalogueList.Publishers, "12", "A"));

        Assert.Equal(code, result.Error?.Definition.Code);
        Assert.Equal(["read 12"], koha.Calls);
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListOutcome.Unavailable, "koha.unavailable")]
    public async Task A_failed_read_of_the_names_is_reported_and_nothing_is_written(ListOutcome outcome, string code)
    {
        var koha = new FakeCatalogueListKoha { FindResult = ListGatewayResult<CatalogueEntry>.Failed(outcome) };

        var result = await RenameAsync(koha, new RenameCatalogueEntryRequest(CatalogueList.Publishers, "12", "A"));

        Assert.Equal(code, result.Error?.Definition.Code);
        Assert.Equal(["read 12", "find Publishers A"], koha.Calls);
    }

    [Theory]
    [InlineData(RenameCatalogueEntryOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(RenameCatalogueEntryOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(RenameCatalogueEntryOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_4_a_failed_write_is_reported_and_never_sent_again(RenameCatalogueEntryOutcome outcome, string code)
    {
        var koha = new FakeCatalogueListKoha { RenameResult = outcome };

        var result = await RenameAsync(koha, new RenameCatalogueEntryRequest(CatalogueList.Publishers, "12", "A"));

        Assert.Equal(code, result.Error?.Definition.Code);
        Assert.Equal("catalogue_lists.rename_publisher", result.Error?.Operation);
        Assert.Equal(["read 12", "find Publishers A", "rename 12 A"], koha.Calls);
    }

    private static Task<ApplicationResult<CatalogueEntryResponse>> RenameAsync(
        FakeCatalogueListKoha koha,
        RenameCatalogueEntryRequest request) =>
        new RenameCatalogueEntryUseCase(koha, koha, koha).ExecuteAsync(request, TestContext.Current.CancellationToken);
}
