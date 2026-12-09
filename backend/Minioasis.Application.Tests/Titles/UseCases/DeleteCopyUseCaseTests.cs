using Minioasis.Application.Items.Outcomes;
using Minioasis.Application.Items.Responses;
using Minioasis.Application.Items.Results;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Titles.TestDoubles;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using Xunit;

namespace Minioasis.Application.Tests.Titles.UseCases;

public sealed class DeleteCopyUseCaseTests
{
    [Fact]
    public async Task Reads_the_copy_then_deletes_it_once()
    {
        var koha = new FakeTitleKoha();

        var result = await DeleteAsync(koha, "42", "17");

        Assert.Equal(new CopyChangedResponse("17"), result.Value);
        Assert.Equal(["getItem", "deleteCopy"], koha.Calls);
        Assert.Equal(17, koha.RequestedCopyId!.Value);
    }

    [Theory]
    [InlineData("0", "17", "titles.invalid_identifier")]
    [InlineData("x", "x", "titles.invalid_identifier")]
    [InlineData("42", "0", "titles.invalid_copy_identifier")]
    [InlineData("42", "1.5", "titles.invalid_copy_identifier")]
    public async Task Rule_1_an_invalid_number_is_refused_without_calling_koha(string id, string copyId, string code)
    {
        var koha = new FakeTitleKoha();

        var result = await DeleteAsync(koha, id, copyId);

        AssertError(result, code);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Rule_6_a_copy_that_koha_does_not_have_is_not_found_and_nothing_is_deleted()
    {
        var koha = new FakeTitleKoha { GetItemResult = GetItemGatewayResult.Failed(GetItemOutcome.NotFound) };

        var result = await DeleteAsync(koha, "42", "17");

        AssertError(result, "titles.copy_not_found");
        Assert.Equal(new Dictionary<string, string> { ["copyId"] = "17" }, result.Error!.Metadata);
        Assert.Equal(["getItem"], koha.Calls);
    }

    [Fact]
    public async Task Rule_6_a_copy_of_another_title_is_not_found_and_nothing_is_deleted()
    {
        var koha = new FakeTitleKoha { GetItemResult = GetItemGatewayResult.Found(new GetItemResponse("17", "43", "B1", null)) };

        var result = await DeleteAsync(koha, "42", "17");

        AssertError(result, "titles.copy_not_found");
        Assert.Equal(["getItem"], koha.Calls);
    }

    [Theory]
    [InlineData(GetItemOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(GetItemOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(GetItemOutcome.Unavailable, "koha.unavailable")]
    public async Task A_failed_read_of_the_copy_stops_before_the_deletion(GetItemOutcome outcome, string code)
    {
        var koha = new FakeTitleKoha { GetItemResult = GetItemGatewayResult.Failed(outcome) };

        var result = await DeleteAsync(koha, "42", "17");

        AssertError(result, code);
        Assert.Equal(["getItem"], koha.Calls);
    }

    [Theory]
    [InlineData(DeleteCopyOutcome.OnLoan, "titles.copy_on_loan")]
    [InlineData(DeleteCopyOutcome.Reserved, "titles.copy_reserved")]
    [InlineData(DeleteCopyOutcome.Refused, "titles.copy_not_removed")]
    [InlineData(DeleteCopyOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(DeleteCopyOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(DeleteCopyOutcome.Unavailable, "koha.unavailable")]
    public async Task Rules_6_and_8_a_refused_or_failed_deletion_is_returned_and_never_sent_again(DeleteCopyOutcome outcome, string code)
    {
        var koha = new FakeTitleKoha { DeleteCopyResult = outcome };

        var result = await DeleteAsync(koha, "42", "17");

        AssertError(result, code);
        Assert.Equal(["getItem", "deleteCopy"], koha.Calls);
    }

    private static Task<ApplicationResult<CopyChangedResponse>> DeleteAsync(FakeTitleKoha koha, string id, string copyId) =>
        new DeleteCopyUseCase(koha, koha).ExecuteAsync(new DeleteCopyRequest(id, copyId), TestContext.Current.CancellationToken);

    private static void AssertError(ApplicationResult<CopyChangedResponse> result, string code)
    {
        Assert.False(result.IsSuccess);
        Assert.Equal(code, result.Error.Definition.Code);
        Assert.Equal("titles.delete_copy", result.Error.Operation);
    }
}
