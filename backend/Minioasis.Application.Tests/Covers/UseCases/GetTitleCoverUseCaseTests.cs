using Minioasis.Application.Covers.Errors;
using Minioasis.Application.Covers.Models;
using Minioasis.Application.Covers.Outcomes;
using Minioasis.Application.Covers.Requests;
using Minioasis.Application.Covers.Results;
using Minioasis.Application.Covers.UseCases;
using Minioasis.Application.Tests.Covers.TestDoubles;
using Minioasis.Application.Tests.Shared.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Covers.UseCases;

public sealed class GetTitleCoverUseCaseTests
{
    [Theory]
    [InlineData(CoverSize.Standard, "read standard 42")]
    [InlineData(CoverSize.Thumbnail, "read thumbnail 42")]
    public async Task Rule_5_returns_the_stored_bytes_of_the_requested_size_unchanged(CoverSize size, string call)
    {
        var stored = WebPBytes.WebP(500);
        var gateway = new FakeCoverStorageGateway { ReadResult = ReadCoverGatewayResult.Found(stored) };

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
        var gateway = new FakeCoverStorageGateway();

        var result = await new GetTitleCoverUseCase(gateway).ExecuteAsync(
            new GetTitleCoverRequest(id, CoverSize.Standard),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Same(CoverErrorDefinitions.InvalidIdentifier, result.Error.Definition);
        Assert.Empty(gateway.Calls);
    }

    [Fact]
    public async Task Reports_a_missing_image_as_not_found_with_the_title_number()
    {
        var gateway = new FakeCoverStorageGateway { ReadResult = ReadCoverGatewayResult.Failed(CoverReadOutcome.NotFound) };

        var result = await new GetTitleCoverUseCase(gateway).ExecuteAsync(
            new GetTitleCoverRequest("42", CoverSize.Thumbnail),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Same(CoverErrorDefinitions.NotFound, result.Error.Definition);
        Assert.Equal(GetTitleCoverUseCase.Operation, result.Error.Operation);
        Assert.Equal("42", result.Error.Metadata["id"]);
    }

    [Theory]
    [InlineData(CoverReadOutcome.AuthenticationFailed, "covers.storage_authentication_failed")]
    [InlineData(CoverReadOutcome.Unavailable, "covers.storage_unavailable")]
    public async Task Reports_each_storage_failure_with_its_own_definition(CoverReadOutcome outcome, string code)
    {
        var gateway = new FakeCoverStorageGateway { ReadResult = ReadCoverGatewayResult.Failed(outcome) };

        var result = await new GetTitleCoverUseCase(gateway).ExecuteAsync(
            new GetTitleCoverRequest("42", CoverSize.Standard),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(code, result.Error.Definition.Code);
        Assert.False(result.Error.Definition.IsClientVisible);
        Assert.Empty(result.Error.Metadata);
    }
}
