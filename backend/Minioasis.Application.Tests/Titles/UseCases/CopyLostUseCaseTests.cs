using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Titles.TestDoubles;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.Results;
using Minioasis.Application.Titles.UseCases;
using Xunit;

namespace Minioasis.Application.Tests.Titles.UseCases;

public sealed class CopyLostUseCaseTests
{
    [Theory]
    [InlineData("available")]
    [InlineData("on_hold")]
    [InlineData("")]
    public async Task Rule_031_2_marks_a_copy_that_is_not_lost_and_not_on_loan_as_lost_once(string status)
    {
        var koha = new FakeCopyLostGateway { Status = CopyStatusGatewayResult.Found(Codes(status)) };

        var result = await LostAsync(koha, "42", "17");

        Assert.Equal(new CopyChangedResponse("17"), result.Value);
        Assert.Equal(["read 42/17", "set 42/17 lost"], koha.Calls);
    }

    [Theory]
    [InlineData("lost")]
    [InlineData("on_hold,lost")]
    public async Task Rule_031_2_a_copy_that_is_already_lost_succeeds_and_nothing_is_written(string status)
    {
        var koha = new FakeCopyLostGateway { Status = CopyStatusGatewayResult.Found(Codes(status)) };

        var result = await LostAsync(koha, "42", "17");

        Assert.True(result.IsSuccess);
        Assert.Equal(["read 42/17"], koha.Calls);
    }

    [Theory]
    [InlineData("checked_out")]
    [InlineData("checked_out,lost")]
    [InlineData("on_hold,checked_out")]
    public async Task Rule_031_2_and_3_a_copy_on_loan_is_refused_by_both_and_nothing_is_written(string status)
    {
        var lostKoha = new FakeCopyLostGateway { Status = CopyStatusGatewayResult.Found(Codes(status)) };
        var foundKoha = new FakeCopyLostGateway { Status = CopyStatusGatewayResult.Found(Codes(status)) };

        var lost = await LostAsync(lostKoha, "42", "17");
        var found = await FoundAsync(foundKoha, "42", "17");

        AssertError(lost, "titles.copy_on_loan", "titles.mark_copy_lost");
        AssertError(found, "titles.copy_on_loan", "titles.mark_copy_found");
        Assert.Equal(["read 42/17"], lostKoha.Calls);
        Assert.Equal(["read 42/17"], foundKoha.Calls);
    }

    [Theory]
    [InlineData("lost")]
    [InlineData("lost,on_hold")]
    public async Task Rule_031_3_marks_a_lost_copy_that_is_not_on_loan_as_found_once(string status)
    {
        var koha = new FakeCopyLostGateway { Status = CopyStatusGatewayResult.Found(Codes(status)) };

        var result = await FoundAsync(koha, "42", "17");

        Assert.Equal(new CopyChangedResponse("17"), result.Value);
        Assert.Equal(["read 42/17", "set 42/17 found"], koha.Calls);
    }

    [Theory]
    [InlineData("available")]
    [InlineData("on_hold")]
    public async Task Rule_031_3_a_copy_that_is_not_lost_succeeds_and_nothing_is_written(string status)
    {
        var koha = new FakeCopyLostGateway { Status = CopyStatusGatewayResult.Found(Codes(status)) };

        var result = await FoundAsync(koha, "42", "17");

        Assert.True(result.IsSuccess);
        Assert.Equal(["read 42/17"], koha.Calls);
    }

    [Theory]
    [InlineData("0", "17", "titles.invalid_identifier")]
    [InlineData("abc", "17", "titles.invalid_identifier")]
    [InlineData("42", "017", "titles.invalid_copy_identifier")]
    [InlineData("42", "2147483648", "titles.invalid_copy_identifier")]
    [InlineData("0", "x", "titles.invalid_identifier")]
    public async Task An_invalid_number_is_refused_by_both_without_calling_koha(string id, string copyId, string code)
    {
        var koha = new FakeCopyLostGateway();

        var lost = await LostAsync(koha, id, copyId);
        var found = await FoundAsync(koha, id, copyId);

        AssertError(lost, code, "titles.mark_copy_lost");
        AssertError(found, code, "titles.mark_copy_found");
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task A_copy_that_the_title_does_not_have_is_not_found_with_its_number_and_nothing_is_written()
    {
        var koha = new FakeCopyLostGateway { Status = CopyStatusGatewayResult.Failed(ReadCopyOutcome.CopyNotFound) };

        var lost = await LostAsync(koha, "42", "17");
        var found = await FoundAsync(koha, "42", "17");

        AssertError(lost, "titles.copy_not_found", "titles.mark_copy_lost");
        AssertError(found, "titles.copy_not_found", "titles.mark_copy_found");
        Assert.Equal(new Dictionary<string, string> { ["copyId"] = "17" }, lost.Error!.Metadata);
        Assert.Equal(["read 42/17", "read 42/17"], koha.Calls);
    }

    [Theory]
    [InlineData(ReadCopyOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ReadCopyOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ReadCopyOutcome.Unavailable, "koha.unavailable")]
    public async Task A_failed_read_is_reported_and_nothing_is_written(ReadCopyOutcome outcome, string code)
    {
        var koha = new FakeCopyLostGateway { Status = CopyStatusGatewayResult.Failed(outcome) };

        var result = await LostAsync(koha, "42", "17");

        AssertError(result, code, "titles.mark_copy_lost");
        Assert.Equal(["read 42/17"], koha.Calls);
    }

    [Fact]
    public async Task Rule_031_4_kohas_404_on_the_write_is_copy_not_found()
    {
        var lostKoha = new FakeCopyLostGateway { SetResult = SetCopyLostOutcome.CopyNotFound };
        var foundKoha = new FakeCopyLostGateway
        {
            Status = CopyStatusGatewayResult.Found(["lost"]),
            SetResult = SetCopyLostOutcome.CopyNotFound,
        };

        var lost = await LostAsync(lostKoha, "42", "17");
        var found = await FoundAsync(foundKoha, "42", "17");

        AssertError(lost, "titles.copy_not_found", "titles.mark_copy_lost");
        AssertError(found, "titles.copy_not_found", "titles.mark_copy_found");
        Assert.Equal(new Dictionary<string, string> { ["copyId"] = "17" }, found.Error!.Metadata);
    }

    [Theory]
    [InlineData(SetCopyLostOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(SetCopyLostOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(SetCopyLostOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_031_4_a_failed_write_is_reported_and_never_sent_again(SetCopyLostOutcome outcome, string code)
    {
        var koha = new FakeCopyLostGateway { SetResult = outcome };

        var result = await LostAsync(koha, "42", "17");

        AssertError(result, code, "titles.mark_copy_lost");
        Assert.Equal(["read 42/17", "set 42/17 lost"], koha.Calls);
    }

    /// <summary>The status codes of a comma-separated list; an empty list has none.</summary>
    private static string[] Codes(string status) => status.Length == 0 ? [] : status.Split(',');

    private static Task<ApplicationResult<CopyChangedResponse>> LostAsync(FakeCopyLostGateway koha, string id, string copyId) =>
        ((IMarkCopyLostUseCase)new CopyLostUseCase(koha)).ExecuteAsync(new MarkCopyLostRequest(id, copyId), TestContext.Current.CancellationToken);

    private static Task<ApplicationResult<CopyChangedResponse>> FoundAsync(FakeCopyLostGateway koha, string id, string copyId) =>
        ((IMarkCopyFoundUseCase)new CopyLostUseCase(koha)).ExecuteAsync(new MarkCopyFoundRequest(id, copyId), TestContext.Current.CancellationToken);

    private static void AssertError(ApplicationResult<CopyChangedResponse> result, string code, string operation)
    {
        Assert.False(result.IsSuccess);
        Assert.Equal(code, result.Error.Definition.Code);
        Assert.Equal(operation, result.Error.Operation);
    }
}
