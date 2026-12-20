using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Titles.TestDoubles;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using Xunit;

namespace Minioasis.Application.Tests.Titles.UseCases;

/// <summary><c>markCopyRepaired</c> (brief 044, part 3, rules 5 and 6).</summary>
public sealed class MarkCopyRepairedUseCaseTests
{
    [Fact]
    public async Task Rules_044_5_and_6_clears_the_mark_of_a_damaged_copy_once_whether_or_not_it_is_on_loan()
    {
        // The gateway is never asked whether the copy is on loan, so a copy on loan is cleared like any other (rule 6).
        var koha = new FakeCopyDamagedGateway { Damaged = true };

        var result = await RepairedAsync(koha, "42", "17");

        Assert.Equal(new CopyChangedResponse("17"), result.Value);
        Assert.Equal(["read 42/17", "clear 42/17"], koha.Calls);
    }

    [Fact]
    public async Task Rule_044_5_a_copy_that_is_not_damaged_succeeds_and_nothing_is_written()
    {
        var koha = new FakeCopyDamagedGateway { Damaged = false };

        var result = await RepairedAsync(koha, "42", "17");

        Assert.Equal(new CopyChangedResponse("17"), result.Value);
        Assert.Equal(["read 42/17"], koha.Calls);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(true, false)]
    public async Task A_copy_that_the_read_or_the_write_does_not_find_is_not_found(bool? damaged, bool clearFindsCopy)
    {
        var koha = new FakeCopyDamagedGateway { Damaged = damaged, ClearFindsCopy = clearFindsCopy };

        var result = await RepairedAsync(koha, "42", "17");

        Assert.Same(TitleErrorDefinitions.CopyNotFound, result.Error!.Definition);
        Assert.Equal("17", result.Error.Metadata["copyId"]);
    }

    [Theory]
    [InlineData("x", "17", "titles.invalid_identifier")]
    [InlineData("042", "17", "titles.invalid_identifier")]
    [InlineData("42", "0", "titles.invalid_copy_identifier")]
    [InlineData("42", null, "titles.invalid_copy_identifier")]
    public async Task Invalid_numbers_are_refused_as_for_marking_a_copy_found_without_calling_koha(string? id, string? copyId, string code)
    {
        var koha = new FakeCopyDamagedGateway();

        var result = await RepairedAsync(koha, id, copyId);

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Empty(koha.Calls);
    }

    private static Task<ApplicationResult<CopyChangedResponse>> RepairedAsync(FakeCopyDamagedGateway koha, string? id, string? copyId) =>
        new MarkCopyRepairedUseCase(koha).ExecuteAsync(new MarkCopyRepairedRequest(id, copyId), TestContext.Current.CancellationToken);
}
