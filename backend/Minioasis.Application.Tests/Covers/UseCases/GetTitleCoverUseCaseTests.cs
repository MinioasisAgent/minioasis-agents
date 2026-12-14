using Minioasis.Application.Covers.Errors;
using Minioasis.Application.Covers.Requests;
using Minioasis.Application.Covers.UseCases;
using Minioasis.Application.Shared.Files;
using Minioasis.Application.Shared.Images;
using Minioasis.Application.Tests.Shared.TestDoubles;
using Minioasis.Application.Titles.Models;
using Xunit;

namespace Minioasis.Application.Tests.Covers.UseCases;

public sealed class GetTitleCoverUseCaseTests
{
    [Theory]
    [InlineData(ImageSize.Standard, "read standard 42")]
    [InlineData(ImageSize.Thumbnail, "read thumbnail 42")]
    public async Task Rule_5_returns_the_stored_bytes_of_the_requested_size_unchanged(ImageSize size, string call)
    {
        var stored = WebPBytes.WebP(500);
        var gateway = new FakeImageStorageGateway<TitleId> { ReadResult = ReadFileGatewayResult.Found(stored) };

        var result = await new GetTitleCoverUseCase(gateway).ExecuteAsync(
            new GetTitleCoverRequest("42", size),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(stored, result.Value.Content.ToArray());
        Assert.Equal([call], gateway.Calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("-3")]
    public async Task Rule_1_rejects_an_invalid_identifier_without_calling_the_storage(string? id)
    {
        var gateway = new FakeImageStorageGateway<TitleId>();

        var result = await new GetTitleCoverUseCase(gateway).ExecuteAsync(
            new GetTitleCoverRequest(id, ImageSize.Standard),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Same(CoverErrorDefinitions.InvalidIdentifier, result.Error.Definition);
        Assert.Empty(gateway.Calls);
    }

    [Fact]
    public async Task Reports_a_missing_image_as_not_found_with_the_title_number()
    {
        var gateway = new FakeImageStorageGateway<TitleId> { ReadResult = ReadFileGatewayResult.Failed(FileReadOutcome.NotFound) };

        var result = await new GetTitleCoverUseCase(gateway).ExecuteAsync(
            new GetTitleCoverRequest("42", ImageSize.Thumbnail),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Same(CoverErrorDefinitions.NotFound, result.Error.Definition);
        Assert.Equal(GetTitleCoverUseCase.Operation, result.Error.Operation);
        Assert.Equal("42", result.Error.Metadata["id"]);
    }

    [Theory]
    [InlineData(FileReadOutcome.AuthenticationFailed, "covers.storage_authentication_failed")]
    [InlineData(FileReadOutcome.Unavailable, "covers.storage_unavailable")]
    public async Task Reports_each_storage_failure_with_its_own_definition(FileReadOutcome outcome, string code)
    {
        var gateway = new FakeImageStorageGateway<TitleId> { ReadResult = ReadFileGatewayResult.Failed(outcome) };

        var result = await new GetTitleCoverUseCase(gateway).ExecuteAsync(
            new GetTitleCoverRequest("42", ImageSize.Standard),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(code, result.Error.Definition.Code);
        Assert.False(result.Error.Definition.IsClientVisible);
        Assert.Empty(result.Error.Metadata);
    }
}
