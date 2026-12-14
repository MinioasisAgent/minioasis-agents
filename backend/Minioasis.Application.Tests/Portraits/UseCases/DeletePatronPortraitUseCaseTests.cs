using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Portraits.Errors;
using Minioasis.Application.Portraits.Requests;
using Minioasis.Application.Portraits.UseCases;
using Minioasis.Application.Shared.Files;
using Minioasis.Application.Tests.Shared.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Portraits.UseCases;

public sealed class DeletePatronPortraitUseCaseTests
{
    [Fact]
    public async Task Rule_4_deletes_the_standard_image_then_the_thumbnail()
    {
        var gateway = new FakeImageStorageGateway<PatronId>();

        var result = await new DeletePatronPortraitUseCase(gateway).ExecuteAsync(
            new DeletePatronPortraitRequest("42"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal("42", result.Value.Id);
        Assert.Equal(["delete standard 42", "delete thumbnail 42"], gateway.Calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1.5")]
    [InlineData("007")]
    public async Task Rule_1_rejects_an_invalid_identifier_without_calling_the_storage(string? id)
    {
        var gateway = new FakeImageStorageGateway<PatronId>();

        var result = await new DeletePatronPortraitUseCase(gateway).ExecuteAsync(
            new DeletePatronPortraitRequest(id),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Same(PortraitErrorDefinitions.InvalidIdentifier, result.Error.Definition);
        Assert.Empty(gateway.Calls);
    }

    [Theory]
    [InlineData(FileWriteOutcome.AuthenticationFailed, "portraits.storage_authentication_failed")]
    [InlineData(FileWriteOutcome.Unavailable, "portraits.storage_unavailable")]
    public async Task Stops_after_a_failed_standard_image_without_deleting_the_thumbnail(FileWriteOutcome outcome, string code)
    {
        var gateway = new FakeImageStorageGateway<PatronId>().ThenWrite(outcome);

        var result = await new DeletePatronPortraitUseCase(gateway).ExecuteAsync(
            new DeletePatronPortraitRequest("42"),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(code, result.Error.Definition.Code);
        Assert.Equal(DeletePatronPortraitUseCase.Operation, result.Error.Operation);
        Assert.Equal(["delete standard 42"], gateway.Calls);
    }

    [Fact]
    public async Task Rule_4_reports_a_failed_thumbnail_after_the_standard_image_was_deleted()
    {
        var gateway = new FakeImageStorageGateway<PatronId>().ThenWrite(FileWriteOutcome.Succeeded, FileWriteOutcome.Unavailable);

        var result = await new DeletePatronPortraitUseCase(gateway).ExecuteAsync(
            new DeletePatronPortraitRequest("42"),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Same(PortraitErrorDefinitions.StorageUnavailable, result.Error.Definition);
        Assert.Equal(["delete standard 42", "delete thumbnail 42"], gateway.Calls);
    }
}
