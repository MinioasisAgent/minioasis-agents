using Minioasis.Application.Tests.Titles.TestDoubles;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.Results;
using Xunit;
using static Minioasis.Application.Tests.Titles.TestDoubles.CopyLostCalls;

namespace Minioasis.Application.Tests.Titles.UseCases;

/// <summary><c>markCopyFound</c> (brief 031, rule 3).</summary>
public sealed class MarkCopyFoundUseCaseTests
{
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
}
