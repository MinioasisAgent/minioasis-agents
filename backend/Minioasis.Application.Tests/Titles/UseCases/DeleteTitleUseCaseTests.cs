using Minioasis.Application.Shared.Files;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Shared.TestDoubles;
using Minioasis.Application.Tests.Titles.TestDoubles;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using Xunit;

namespace Minioasis.Application.Tests.Titles.UseCases;

public sealed class DeleteTitleUseCaseTests
{
    [Fact]
    public async Task Rule_7_deletes_the_title_once_and_then_both_images_of_its_cover()
    {
        var koha = new FakeTitleKoha();
        var covers = new FakeImageStorageGateway<TitleId>();

        var result = await DeleteAsync(koha, covers, "42");

        Assert.Equal(new TitleChangedResponse("42"), result.Value);
        Assert.Equal(["deleteTitle"], koha.Calls);
        Assert.Equal(42, koha.RequestedTitleId!.Value);
        Assert.Equal(["delete standard 42", "delete thumbnail 42"], covers.Calls);
    }

    [Theory]
    [InlineData(FileWriteOutcome.Unavailable)]
    [InlineData(FileWriteOutcome.AuthenticationFailed)]
    public async Task Rule_7_a_failure_of_the_storage_does_not_change_the_response(FileWriteOutcome outcome)
    {
        var covers = new FakeImageStorageGateway<TitleId>().ThenWrite(outcome);

        var result = await DeleteAsync(new FakeTitleKoha(), covers, "42");

        Assert.True(result.IsSuccess);
        Assert.Equal(["delete standard 42"], covers.Calls);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("042")]
    [InlineData("x")]
    public async Task Rule_1_an_invalid_number_is_refused_without_calling_koha_or_the_storage(string id)
    {
        var koha = new FakeTitleKoha();
        var covers = new FakeImageStorageGateway<TitleId>();

        var result = await DeleteAsync(koha, covers, id);

        AssertError(result, "titles.invalid_identifier");
        Assert.Empty(koha.Calls);
        Assert.Empty(covers.Calls);
    }

    [Theory]
    [InlineData(DeleteTitleOutcome.HasCopies, "titles.has_copies")]
    [InlineData(DeleteTitleOutcome.NotFound, "titles.not_found")]
    [InlineData(DeleteTitleOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(DeleteTitleOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(DeleteTitleOutcome.Unavailable, "koha.unavailable")]
    public async Task Rules_7_and_8_a_refused_or_failed_deletion_is_returned_and_the_cover_is_kept(DeleteTitleOutcome outcome, string code)
    {
        var koha = new FakeTitleKoha { DeleteTitleResult = outcome };
        var covers = new FakeImageStorageGateway<TitleId>();

        var result = await DeleteAsync(koha, covers, "42");

        AssertError(result, code);
        Assert.Equal(["deleteTitle"], koha.Calls);
        Assert.Empty(covers.Calls);
    }

    [Fact]
    public async Task Rule_7_a_title_that_koha_does_not_have_is_not_found_with_its_number()
    {
        var result = await DeleteAsync(new FakeTitleKoha { DeleteTitleResult = DeleteTitleOutcome.NotFound }, new FakeImageStorageGateway<TitleId>(), "42");

        Assert.Equal(new Dictionary<string, string> { ["id"] = "42" }, result.Error?.Metadata);
    }

    private static Task<ApplicationResult<TitleChangedResponse>> DeleteAsync(FakeTitleKoha koha, FakeImageStorageGateway<TitleId> covers, string id) =>
        new DeleteTitleUseCase(koha, covers).ExecuteAsync(new DeleteTitleRequest(id), TestContext.Current.CancellationToken);

    private static void AssertError(ApplicationResult<TitleChangedResponse> result, string code)
    {
        Assert.False(result.IsSuccess);
        Assert.Equal(code, result.Error.Definition.Code);
        Assert.Equal("titles.delete", result.Error.Operation);
    }
}
