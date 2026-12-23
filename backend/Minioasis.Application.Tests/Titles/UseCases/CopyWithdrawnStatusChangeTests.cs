using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Titles.TestDoubles;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using Xunit;

namespace Minioasis.Application.Tests.Titles.UseCases;

/// <summary><c>withdrawCopy</c> and <c>putBackCopy</c> through their shared steps (brief 055, rules 1 to 3).</summary>
public sealed class CopyWithdrawnStatusChangeTests
{
    [Theory]
    [InlineData("available")]
    [InlineData("lost,damaged")]
    public async Task Rule_055_1_withdraws_a_copy_that_is_not_on_loan_and_not_reserved_once(string status)
    {
        var koha = new FakeCopyStatusGateway { Status = status.Split(',') };

        var result = await WithdrawAsync(koha, "42", "17");

        Assert.Equal(new CopyChangedResponse("17"), result.Value);
        Assert.Equal(["read 42/17", "set 42/17 withdrawn"], koha.Calls);
    }

    [Theory]
    [InlineData("checked_out", "titles.copy_on_loan")]
    [InlineData("on_hold,checked_out", "titles.copy_on_loan")]
    [InlineData("on_hold", "titles.copy_set_aside")]
    [InlineData("lost,on_hold", "titles.copy_set_aside")]
    public async Task Rule_055_1_a_copy_on_loan_or_reserved_is_refused_and_nothing_is_written(string status, string code)
    {
        var koha = new FakeCopyStatusGateway { Status = status.Split(',') };

        var result = await WithdrawAsync(koha, "42", "17");

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal(["read 42/17"], koha.Calls);
    }

    [Theory]
    [InlineData("withdrawn")]
    [InlineData("withdrawn,on_hold")]
    [InlineData("checked_out,withdrawn")]
    public async Task Rule_055_1_a_copy_that_is_already_withdrawn_succeeds_before_the_refusals_and_nothing_is_written(string status)
    {
        var koha = new FakeCopyStatusGateway { Status = status.Split(',') };

        var result = await WithdrawAsync(koha, "42", "17");

        Assert.True(result.IsSuccess);
        Assert.Equal(["read 42/17"], koha.Calls);
    }

    [Theory]
    [InlineData("withdrawn")]
    [InlineData("checked_out,withdrawn")]
    [InlineData("withdrawn,on_hold")]
    [InlineData("lost,damaged,withdrawn")]
    public async Task Rule_055_2_puts_a_withdrawn_copy_back_once_whatever_its_other_statuses_are(string status)
    {
        var koha = new FakeCopyStatusGateway { Status = status.Split(',') };

        var result = await PutBackAsync(koha, "42", "17");

        Assert.Equal(new CopyChangedResponse("17"), result.Value);
        Assert.Equal(["read 42/17", "set 42/17 back"], koha.Calls);
    }

    [Theory]
    [InlineData("available")]
    [InlineData("checked_out")]
    [InlineData("on_hold")]
    public async Task Rule_055_2_putting_back_a_copy_that_is_not_withdrawn_succeeds_and_nothing_is_written(string status)
    {
        var koha = new FakeCopyStatusGateway { Status = status.Split(',') };

        var result = await PutBackAsync(koha, "42", "17");

        Assert.True(result.IsSuccess);
        Assert.Equal(["read 42/17"], koha.Calls);
    }

    [Theory]
    [InlineData("x", "17", "titles.invalid_identifier")]
    [InlineData("42", "0", "titles.invalid_copy_identifier")]
    public async Task An_invalid_number_is_refused_by_both_without_calling_koha(string id, string copyId, string code)
    {
        var koha = new FakeCopyStatusGateway();

        var withdrawn = await WithdrawAsync(koha, id, copyId);
        var putBack = await PutBackAsync(koha, id, copyId);

        Assert.Equal((code, code), (withdrawn.Error!.Definition.Code, putBack.Error!.Definition.Code));
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task A_copy_that_the_title_does_not_have_is_not_found_with_its_number_and_nothing_is_written()
    {
        var koha = new FakeCopyStatusGateway { Status = null };

        AssertCopyNotFound(await WithdrawAsync(koha, "42", "17"));
        AssertCopyNotFound(await PutBackAsync(koha, "42", "17"));
        Assert.Equal(["read 42/17", "read 42/17"], koha.Calls);
    }

    [Fact]
    public async Task Rule_055_3_kohas_404_on_the_write_is_copy_not_found_and_the_write_is_sent_once()
    {
        var available = new FakeCopyStatusGateway { SetFindsCopy = false };
        var withdrawn = new FakeCopyStatusGateway { Status = ["withdrawn"], SetFindsCopy = false };

        AssertCopyNotFound(await WithdrawAsync(available, "42", "17"));
        AssertCopyNotFound(await PutBackAsync(withdrawn, "42", "17"));
        Assert.Equal(["read 42/17", "set 42/17 withdrawn"], available.Calls);
        Assert.Equal(["read 42/17", "set 42/17 back"], withdrawn.Calls);
    }

    private static void AssertCopyNotFound(ApplicationResult<CopyChangedResponse> result)
    {
        Assert.Same(TitleErrorDefinitions.CopyNotFound, result.Error!.Definition);
        Assert.Equal("17", result.Error.Metadata["copyId"]);
    }

    private static Task<ApplicationResult<CopyChangedResponse>> WithdrawAsync(FakeCopyStatusGateway koha, string id, string copyId) =>
        new WithdrawCopyUseCase(new CopyWithdrawnStatusChange(koha))
            .ExecuteAsync(new WithdrawCopyRequest(id, copyId), TestContext.Current.CancellationToken);

    private static Task<ApplicationResult<CopyChangedResponse>> PutBackAsync(FakeCopyStatusGateway koha, string id, string copyId) =>
        new PutBackCopyUseCase(new CopyWithdrawnStatusChange(koha))
            .ExecuteAsync(new PutBackCopyRequest(id, copyId), TestContext.Current.CancellationToken);
}
