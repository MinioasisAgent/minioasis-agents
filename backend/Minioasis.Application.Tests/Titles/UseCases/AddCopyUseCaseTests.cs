using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Titles.TestDoubles;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.Results;
using Minioasis.Application.Titles.UseCases;
using Xunit;

namespace Minioasis.Application.Tests.Titles.UseCases;

public sealed class AddCopyUseCaseTests
{
    [Fact]
    public async Task Sends_the_checked_copy_once_and_returns_the_copy_that_koha_created()
    {
        var koha = new FakeTitleKoha { AddCopyResult = AddCopyGatewayResult.Added(new StoredCopy(17, "B000123", "851.486", null, null)) };

        var result = await AddAsync(koha, TitleRequests.Copy("42", " B000123 ", " 851.486 "));

        Assert.Equal(new CopyCreatedResponse("17", "B000123", "851.486", null, null), result.Value);
        Assert.Equal(["addCopy"], koha.Calls);
        Assert.Equal(42, koha.RequestedTitleId!.Value);
        Assert.Equal(("B000123", "851.486"), (koha.SentCopy!.Barcode, koha.SentCopy.ShelfMark));
    }

    [Fact]
    public async Task Rule_032_3_a_source_is_read_by_its_number_sent_as_the_number_and_returned_with_its_name()
    {
        var koha = new FakeTitleKoha
        {
            AddCopyResult = AddCopyGatewayResult.Added(new StoredCopy(17, "B000123", null, "8", null)),
        };

        var result = await AddAsync(koha, TitleRequests.Copy("42", "B000123", sourceId: " 8 "));

        Assert.Equal(new CopyCreatedResponse("17", "B000123", null, new ListValueResponse("8", "Book Fair", InList: true), null), result.Value);
        Assert.Equal(["readEntries 8", "addCopy"], koha.Calls);
        Assert.Equal("8", koha.SentCopy!.SourceId);
    }

    [Fact]
    public async Task Rule_031_1_the_price_is_sent_and_the_answer_has_the_price_that_koha_holds()
    {
        var koha = new FakeTitleKoha { AddCopyResult = AddCopyGatewayResult.Added(new StoredCopy(17, "B000123", null, null, 45.9m)) };

        var result = await AddAsync(koha, TitleRequests.Copy("42", "B000123") with
        {
            Price = SubmittedNumber.Of(45.90m)
        });

        Assert.Equal(45.90m, koha.SentCopy!.Price);
        Assert.Equal(new CopyCreatedResponse("17", "B000123", null, null, 45.9m), result.Value);
    }

    [Fact]
    public async Task Rule_031_1_an_invalid_price_is_refused_before_the_source_list_is_read_and_nothing_is_written()
    {
        var koha = new FakeTitleKoha();

        var result = await AddAsync(koha, TitleRequests.Copy("42", "B000123", sourceId: "8") with
        {
            Price = SubmittedNumber.Of(1000000m)
        });

        Assert.Equal("titles.invalid_price", result.Error!.Definition.Code);
        Assert.Equal("titles.add_copy", result.Error.Operation);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Rule_032_3_a_copy_without_a_source_reads_no_entries()
    {
        var koha = new FakeTitleKoha();

        await AddAsync(koha, TitleRequests.Copy("42", "B000123", sourceId: " "));

        Assert.Equal(["addCopy"], koha.Calls);
        Assert.Null(koha.SentCopy!.SourceId);
    }

    [Theory]
    [InlineData("99", "readEntries 99")]
    [InlineData("5", "readEntries 5")]
    [InlineData("Book Fair", null)]
    public async Task Rule_032_3_a_source_that_is_not_an_entry_of_the_source_list_is_refused_without_a_write(string sourceId, string? read)
    {
        var koha = new FakeTitleKoha();

        var result = await AddAsync(koha, TitleRequests.Copy("42", "B000123", sourceId: sourceId));

        Assert.Equal("titles.invalid_source", result.Error?.Definition.Code);
        Assert.Equal(read is null ? [] : [read], koha.Calls);
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_032_3_a_failed_read_of_the_source_is_reported_without_a_write(ListOutcome outcome, string code)
    {
        var koha = new FakeTitleKoha { CatalogueListFailure = outcome };

        var result = await AddAsync(koha, TitleRequests.Copy("42", "B000123", sourceId: "8"));

        Assert.Equal(code, result.Error?.Definition.Code);
        Assert.Equal("titles.add_copy", result.Error?.Operation);
        Assert.DoesNotContain("addCopy", koha.Calls);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("042")]
    [InlineData("x")]
    public async Task Rule_013_1_the_number_is_checked_first_and_an_invalid_one_is_refused_without_calling_koha(string id)
    {
        var koha = new FakeTitleKoha();

        var result = await AddAsync(koha, new AddCopyRequest(id) { IsMalformed = true });

        Assert.Equal("titles.invalid_identifier", result.Error?.Definition.Code);
        Assert.Empty(koha.Calls);
    }

    [Theory]
    [InlineData(true, "B1", "titles.invalid_request")]
    [InlineData(false, "", "titles.invalid_barcode")]
    [InlineData(false, "123456789012345678901234567890123", "titles.invalid_barcode")]
    public async Task Rule_013_6_an_invalid_body_is_refused_without_calling_koha(bool malformed, string barcode, string code)
    {
        var koha = new FakeTitleKoha();

        var result = await AddAsync(koha, TitleRequests.Copy("42", barcode) with
        {
            IsMalformed = malformed
        });

        Assert.Equal(code, result.Error?.Definition.Code);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Rule_013_10_a_barcode_in_use_names_the_barcode()
    {
        var koha = new FakeTitleKoha { AddCopyResult = AddCopyGatewayResult.Failed(AddCopyOutcome.BarcodeInUse) };

        var result = await AddAsync(koha, TitleRequests.Copy("42", " B000123 "));

        Assert.Equal("titles.barcode_in_use", result.Error?.Definition.Code);
        Assert.Equal(new Dictionary<string, string> { ["barcode"] = "B000123" }, result.Error?.Metadata);
    }

    [Fact]
    public async Task Rule_013_10_a_title_that_koha_does_not_have_is_not_found_with_its_number()
    {
        var koha = new FakeTitleKoha { AddCopyResult = AddCopyGatewayResult.Failed(AddCopyOutcome.TitleNotFound) };

        var result = await AddAsync(koha, TitleRequests.Copy("42", "B1"));

        Assert.Equal("titles.not_found", result.Error?.Definition.Code);
        Assert.Equal(new Dictionary<string, string> { ["id"] = "42" }, result.Error?.Metadata);
    }

    [Theory]
    [InlineData(AddCopyOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(AddCopyOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(AddCopyOutcome.Unavailable, "koha.unavailable")]
    public async Task Rules_013_9_and_10_a_failed_write_is_reported_and_never_sent_again(AddCopyOutcome outcome, string code)
    {
        var koha = new FakeTitleKoha { AddCopyResult = AddCopyGatewayResult.Failed(outcome) };

        var result = await AddAsync(koha, TitleRequests.Copy("42", "B1"));

        Assert.Equal(code, result.Error?.Definition.Code);
        Assert.Equal("titles.add_copy", result.Error?.Operation);
        Assert.Equal(["addCopy"], koha.Calls);
    }

    private static Task<ApplicationResult<CopyCreatedResponse>> AddAsync(FakeTitleKoha koha, AddCopyRequest request) =>
        new AddCopyUseCase(koha, koha).ExecuteAsync(request, TestContext.Current.CancellationToken);
}
