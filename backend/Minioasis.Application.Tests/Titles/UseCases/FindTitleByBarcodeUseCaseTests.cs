using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Titles.TestDoubles;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using Xunit;

namespace Minioasis.Application.Tests.Titles.UseCases;

/// <summary><c>findTitleByBarcode</c>, brief 059, part 3, rules 1 to 3.</summary>
public sealed class FindTitleByBarcodeUseCaseTests
{
    [Theory]
    [InlineData(" \t 30001 \n", "30001")]
    [InlineData("3", "3")]
    [InlineData("  12345678901234567890123456789012  ", "12345678901234567890123456789012")]
    public async Task Rule_1_removes_the_white_space_around_a_barcode_of_1_to_32_characters(string typed, string searched)
    {
        var gateway = new FakeFindTitleByBarcodeGateway(Title(12, "The Little Prince"));

        var result = await ExecuteAsync(gateway, typed);

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal([searched], gateway.Barcodes);
    }

    [Theory]
    [InlineData("", "titles.invalid_barcode")]
    [InlineData(" \t ", "titles.invalid_barcode")]
    [InlineData("123456789012345678901234567890123", "titles.invalid_barcode")]
    [InlineData(null, "invalid_request")]
    public async Task Rule_1_refuses_any_other_barcode_without_calling_koha(string? typed, string code)
    {
        var gateway = new FakeFindTitleByBarcodeGateway(Title(12, "The Little Prince"));

        var result = await ExecuteAsync(gateway, typed);

        Assert.False(result.IsSuccess);
        Assert.Equal(code, result.Error.Definition.Code);
        Assert.Empty(gateway.Barcodes);
    }

    [Fact]
    public async Task Rule_2_a_barcode_that_no_copy_has_is_not_found_and_the_error_names_the_barcode_without_white_space()
    {
        var result = await ExecuteAsync(new FakeFindTitleByBarcodeGateway(null), " 3000 ");

        Assert.False(result.IsSuccess);
        Assert.Equal("titles.barcode_not_found", result.Error.Definition.Code);
        Assert.Equal("3000", result.Error.Metadata["barcode"]);
    }

    [Theory]
    [InlineData("The Little Prince")]
    [InlineData(null)]
    public async Task Rule_3_answers_with_the_number_and_the_name_of_the_title_or_null_when_it_has_no_name(string? name)
    {
        var result = await ExecuteAsync(new FakeFindTitleByBarcodeGateway(Title(12, name)), "30001");

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal(new TitleOfCopyResponse("12", name), result.Value);
    }

    private static TitleOfCopy Title(int number, string? name) =>
        new(TitleId.TryCreate(number, out var titleId) ? titleId : throw new ArgumentOutOfRangeException(nameof(number)), name);

    private static Task<ApplicationResult<TitleOfCopyResponse>> ExecuteAsync(FakeFindTitleByBarcodeGateway gateway, string? barcode) =>
        new FindTitleByBarcodeUseCase(gateway).ExecuteAsync(new FindTitleByBarcodeRequest(barcode), TestContext.Current.CancellationToken);
}
