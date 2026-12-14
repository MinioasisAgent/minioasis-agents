using Minioasis.Application.Covers.Errors;
using Minioasis.Application.Covers.Requests;
using Minioasis.Application.Covers.UseCases;
using Minioasis.Application.Shared.Files;
using Minioasis.Application.Tests.Shared.TestDoubles;
using Minioasis.Application.Titles.Models;
using Xunit;

namespace Minioasis.Application.Tests.Covers.UseCases;

public sealed class DeleteTitleCoverUseCaseTests
{
    [Fact]
    public async Task Rule_4_deletes_the_standard_image_then_the_thumbnail()
    {
        var gateway = new FakeImageStorageGateway<TitleId>();

        var result = await new DeleteTitleCoverUseCase(gateway).ExecuteAsync(
            new DeleteTitleCoverRequest("42"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(["delete standard 42", "delete thumbnail 42"], gateway.Calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1.5")]
    public async Task Rule_1_rejects_an_invalid_identifier_without_calling_the_storage(string? id)
    {
        var gateway = new FakeImageStorageGateway<TitleId>();

        var result = await new DeleteTitleCoverUseCase(gateway).ExecuteAsync(
            new DeleteTitleCoverRequest(id),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Same(CoverErrorDefinitions.InvalidIdentifier, result.Error.Definition);
        Assert.Empty(gateway.Calls);
    }

    [Theory]
    [InlineData(FileWriteOutcome.AuthenticationFailed, "covers.storage_authentication_failed")]
    [InlineData(FileWriteOutcome.Unavailable, "covers.storage_unavailable")]
    public async Task Stops_after_a_failed_standard_image_without_deleting_the_thumbnail(FileWriteOutcome outcome, string code)
    {
        var gateway = new FakeImageStorageGateway<TitleId>().ThenWrite(outcome);

        var result = await new DeleteTitleCoverUseCase(gateway).ExecuteAsync(
            new DeleteTitleCoverRequest("42"),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(code, result.Error.Definition.Code);
        Assert.Equal(DeleteTitleCoverUseCase.Operation, result.Error.Operation);
        Assert.Equal(["delete standard 42"], gateway.Calls);
    }

    [Fact]
    public async Task Rule_6_reports_a_failed_thumbnail_after_the_standard_image_was_deleted()
    {
        var gateway = new FakeImageStorageGateway<TitleId>().ThenWrite(FileWriteOutcome.Succeeded, FileWriteOutcome.Unavailable);

        var result = await new DeleteTitleCoverUseCase(gateway).ExecuteAsync(
            new DeleteTitleCoverRequest("42"),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Same(CoverErrorDefinitions.StorageUnavailable, result.Error.Definition);
        Assert.Equal(["delete standard 42", "delete thumbnail 42"], gateway.Calls);
    }
}
