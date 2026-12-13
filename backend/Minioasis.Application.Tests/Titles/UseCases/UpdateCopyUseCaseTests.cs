using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Titles.TestDoubles;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.Results;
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
    public async Task Rule_031_1_the_price_is_sent_and_a_copy_saved_without_a_price_is_sent_without_one()
    {
        var priced = new FakeTitleKoha();
        var none = new FakeTitleKoha();

        await UpdateAsync(priced, "42", "17", "B1", price: 45.9m);
        await UpdateAsync(none, "42", "17", "B1");

        Assert.Equal(45.9m, priced.SentCopy!.Price);
        Assert.Null(none.SentCopy!.Price);
        Assert.Equal(["updateCopy"], none.Calls);
    }

    [Fact]
    public async Task Rule_031_1_an_invalid_price_is_refused_without_calling_koha()
    {
        var koha = new FakeTitleKoha();

        var result = await UpdateAsync(koha, "42", "17", "B1", source: "Book Fair", price: 0.001m);

        AssertError(result, "titles.invalid_price");
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Rule_5_an_empty_shelf_mark_is_sent_as_none()
    {
        var koha = new FakeTitleKoha();

        await UpdateAsync(koha, "42", "17", "B1", "  ");

        Assert.Null(koha.SentCopy!.ShelfMark);
    }

    [Fact]
    public async Task Rule_026_5_a_copy_saved_without_a_source_is_sent_without_one_and_nothing_is_read()
    {
        var koha = new FakeTitleKoha();

        var result = await UpdateAsync(koha, "42", "17", "B1", source: "  ");

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal(["updateCopy"], koha.Calls);
        Assert.Null(koha.SentCopy!.Source);
    }

    [Theory]
    [InlineData("Old Shop")]
    [InlineData(" Old Shop ")]
    public async Task Rule_026_5_the_source_that_the_copy_holds_now_is_kept_without_reading_the_list(string source)
    {
        var koha = new FakeTitleKoha { CopySourceResult = CopySourceGatewayResult.Found("Old Shop ") };

        var result = await UpdateAsync(koha, "42", "17", "B1", source: source);

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal(["readCopySource", "updateCopy"], koha.Calls);
        Assert.Equal((42, 17), (koha.RequestedTitleId!.Value, koha.RequestedCopyId!.Value));
        Assert.Equal("Old Shop", koha.SentCopy!.Source);
    }

    [Fact]
    public async Task Rule_026_5_another_source_is_checked_against_the_list_and_sent_as_the_list_spells_it()
    {
        var koha = new FakeTitleKoha { CopySourceResult = CopySourceGatewayResult.Found("Old Shop") };

        var result = await UpdateAsync(koha, "42", "17", "B1", source: "book fair");

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal(["readCopySource", "findSource book fair", "updateCopy"], koha.Calls);
        Assert.Equal("Book Fair", koha.SentCopy!.Source);
    }

    [Fact]
    public async Task Rule_026_5_a_source_that_differs_from_the_held_one_only_in_letter_case_is_sent_as_the_list_spells_it()
    {
        var koha = new FakeTitleKoha { CopySourceResult = CopySourceGatewayResult.Found("BOOK FAIR") };

        var result = await UpdateAsync(koha, "42", "17", "B1", source: "Book Fair");

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal(["readCopySource", "findSource Book Fair", "updateCopy"], koha.Calls);
        Assert.Equal("Book Fair", koha.SentCopy!.Source);
    }

    [Fact]
    public async Task Rule_026_5_a_source_that_is_neither_in_the_list_nor_held_by_the_copy_is_refused_without_a_write()
    {
        var koha = new FakeTitleKoha { CopySourceResult = CopySourceGatewayResult.Found(null) };

        var result = await UpdateAsync(koha, "42", "17", "B1", source: "Nowhere");

        AssertError(result, "titles.invalid_source");
        Assert.DoesNotContain("updateCopy", koha.Calls);
    }

    [Fact]
    public async Task Rule_026_5_a_copy_that_the_read_does_not_find_is_not_found_with_its_number_and_not_written()
    {
        var koha = new FakeTitleKoha { CopySourceResult = CopySourceGatewayResult.Failed(ReadCopyOutcome.CopyNotFound) };

        var result = await UpdateAsync(koha, "42", "17", "B1", source: "Book Fair");

        AssertError(result, "titles.copy_not_found");
        Assert.Equal(new Dictionary<string, string> { ["copyId"] = "17" }, result.Error!.Metadata);
        Assert.Equal(["readCopySource"], koha.Calls);
    }

    [Theory]
    [InlineData(ReadCopyOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ReadCopyOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ReadCopyOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_026_5_a_failed_read_of_the_copy_is_reported_without_a_write(ReadCopyOutcome outcome, string code)
    {
        var koha = new FakeTitleKoha { CopySourceResult = CopySourceGatewayResult.Failed(outcome) };

        var result = await UpdateAsync(koha, "42", "17", "B1", source: "Book Fair");

        AssertError(result, code);
        Assert.Equal(["readCopySource"], koha.Calls);
    }

    [Fact]
    public async Task Rule_026_5_a_failed_read_of_the_source_list_is_reported_without_a_write()
    {
        var koha = new FakeTitleKoha { CatalogueListFailure = ListOutcome.Unavailable };

        var result = await UpdateAsync(koha, "42", "17", "B1", source: "Book Fair");

        AssertError(result, "koha.unavailable");
        Assert.DoesNotContain("updateCopy", koha.Calls);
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
        string? shelfMark = null,
        string? source = null,
        decimal? price = null) =>
        new UpdateCopyUseCase(koha, koha).ExecuteAsync(
            new UpdateCopyRequest(
                copyId,
                TitleRequests.Copy(id, barcode, shelfMark, source) with
                {
                    Price = price is { } value ? SubmittedNumber.Of(value) : SubmittedNumber.Absent,
                }),
            TestContext.Current.CancellationToken);

    private static void AssertError(ApplicationResult<CopyChangedResponse> result, string code)
    {
        Assert.False(result.IsSuccess);
        Assert.Equal(code, result.Error.Definition.Code);
        Assert.Equal("titles.update_copy", result.Error.Operation);
    }
}
