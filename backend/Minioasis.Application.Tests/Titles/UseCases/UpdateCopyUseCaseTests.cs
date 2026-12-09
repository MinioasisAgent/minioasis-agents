using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Titles.TestDoubles;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using Xunit;

namespace Minioasis.Application.Tests.Titles.UseCases;

public sealed class UpdateCopyUseCaseTests
{
    [Fact]
    public async Task Sends_the_checked_barcode_and_shelf_mark_once_for_the_title_and_the_copy()
    {
        var koha = new FakeTitleKoha();

        var result = await UpdateAsync(koha, "42", "17", " B000123 ", " 851.486 ");

        Assert.Equal(new CopyChangedResponse("17"), result.Value);
        Assert.Equal(["updateCopy"], koha.Calls);
        Assert.Equal((42, 17), (koha.RequestedTitleId!.Value, koha.RequestedCopyId!.Value));
        Assert.Equal(("B000123", "851.486"), (koha.SentCopy!.Barcode, koha.SentCopy.ShelfMark));
    }

    [Fact]
    public async Task Rule_5_an_empty_shelf_mark_is_sent_as_none()
    {
        var koha = new FakeTitleKoha();

        await UpdateAsync(koha, "42", "17", "B1", "  ");

        Assert.Null(koha.SentCopy!.ShelfMark);
    }

    [Theory]
    [InlineData("0", "17", "titles.invalid_identifier")]
    [InlineData("x", "x", "titles.invalid_identifier")]
    [InlineData("42", "0", "titles.invalid_copy_identifier")]
    [InlineData("42", "017", "titles.invalid_copy_identifier")]
    [InlineData("42", "2147483648", "titles.invalid_copy_identifier")]
    public async Task Rule_1_the_numbers_are_checked_first_and_an_invalid_one_is_refused_without_calling_koha(
        string id,
        string copyId,
        string code)
    {
        var koha = new FakeTitleKoha();

        var result = await UpdateAsync(koha, id, copyId, barcode: "");

        AssertError(result, code);
        Assert.Empty(koha.Calls);
    }

    [Theory]
    [InlineData("", "titles.invalid_barcode")]
    [InlineData("123456789012345678901234567890123", "titles.invalid_barcode")]
    public async Task Rule_2_an_invalid_body_is_refused_without_calling_koha(string barcode, string code)
    {
        var koha = new FakeTitleKoha();

        var result = await UpdateAsync(koha, "42", "17", barcode);

        AssertError(result, code);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Rule_5_a_copy_that_the_title_does_not_have_is_not_found_with_its_number()
    {
        var koha = new FakeTitleKoha { UpdateCopyResult = UpdateCopyOutcome.CopyNotFound };

        var result = await UpdateAsync(koha, "42", "17", "B1");

        AssertError(result, "titles.copy_not_found");
        Assert.Equal(new Dictionary<string, string> { ["copyId"] = "17" }, result.Error!.Metadata);
    }

    [Fact]
    public async Task Rule_5_a_barcode_in_use_names_the_barcode()
    {
        var koha = new FakeTitleKoha { UpdateCopyResult = UpdateCopyOutcome.BarcodeInUse };

        var result = await UpdateAsync(koha, "42", "17", " B000123 ");

        AssertError(result, "titles.barcode_in_use");
        Assert.Equal(new Dictionary<string, string> { ["barcode"] = "B000123" }, result.Error!.Metadata);
    }

    [Theory]
    [InlineData(UpdateCopyOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(UpdateCopyOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(UpdateCopyOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_8_a_failed_write_is_reported_and_never_sent_again(UpdateCopyOutcome outcome, string code)
    {
        var koha = new FakeTitleKoha { UpdateCopyResult = outcome };

        var result = await UpdateAsync(koha, "42", "17", "B1");

        AssertError(result, code);
        Assert.Equal(["updateCopy"], koha.Calls);
    }

    private static Task<ApplicationResult<CopyChangedResponse>> UpdateAsync(
        FakeTitleKoha koha,
        string id,
        string copyId,
        string barcode,
        string? shelfMark = null) =>
        new UpdateCopyUseCase(koha).ExecuteAsync(
            new UpdateCopyRequest(copyId, TitleRequests.Copy(id, barcode, shelfMark)),
            TestContext.Current.CancellationToken);

    private static void AssertError(ApplicationResult<CopyChangedResponse> result, string code)
    {
        Assert.False(result.IsSuccess);
        Assert.Equal(code, result.Error.Definition.Code);
        Assert.Equal("titles.update_copy", result.Error.Operation);
    }
}
