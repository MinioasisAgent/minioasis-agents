using Minioasis.Application.Tests.Titles.TestDoubles;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.Results;
using Xunit;
using static Minioasis.Application.Tests.Titles.TestDoubles.CopyLostCalls;

namespace Minioasis.Application.Tests.Titles.UseCases;

/// <summary><c>markCopyLost</c> (brief 031, rules 2 and 4).</summary>
public sealed class MarkCopyLostUseCaseTests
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
}
