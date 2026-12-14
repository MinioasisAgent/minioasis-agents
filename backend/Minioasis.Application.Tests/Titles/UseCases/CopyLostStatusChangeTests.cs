using Minioasis.Application.Tests.Titles.TestDoubles;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Results;
using Xunit;
using static Minioasis.Application.Tests.Titles.TestDoubles.CopyLostCalls;

namespace Minioasis.Application.Tests.Titles.UseCases;

/// <summary>
/// The steps that <c>markCopyLost</c> and <c>markCopyFound</c> share (brief 031), through both use cases.
/// </summary>
public sealed class CopyLostStatusChangeTests
{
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
}
