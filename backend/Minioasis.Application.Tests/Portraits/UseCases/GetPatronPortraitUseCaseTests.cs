using Minioasis.Application.Portraits.Errors;
using Minioasis.Application.Portraits.Models;
using Minioasis.Application.Portraits.Outcomes;
using Minioasis.Application.Portraits.Requests;
using Minioasis.Application.Portraits.Results;
using Minioasis.Application.Portraits.UseCases;
using Minioasis.Application.Tests.Portraits.TestDoubles;
using Minioasis.Application.Tests.Shared.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Portraits.UseCases;

public sealed class GetPatronPortraitUseCaseTests
{
    [Theory]
    [InlineData(PortraitSize.Standard, "read standard 42")]
    [InlineData(PortraitSize.Thumbnail, "read thumbnail 42")]
    public async Task Rule_4_returns_the_stored_bytes_of_the_requested_size_unchanged(PortraitSize size, string call)
    {
        var stored = WebPBytes.WebP(500);
        var gateway = new FakePortraitStorageGateway { ReadResult = ReadPortraitGatewayResult.Found(stored) };

        var result = await new GetPatronPortraitUseCase(gateway).ExecuteAsync(
            new GetPatronPortraitRequest("42", size),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(stored, result.Value.Content.ToArray());
        Assert.Equal([call], gateway.Calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("-3")]
    [InlineData("2147483648")]
    public async Task Rule_1_rejects_an_invalid_identifier_without_calling_the_storage(string? id)
    {
        var gateway = new FakePortraitStorageGateway();

        var result = await new GetPatronPortraitUseCase(gateway).ExecuteAsync(
            new GetPatronPortraitRequest(id, PortraitSize.Standard),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Same(PortraitErrorDefinitions.InvalidIdentifier, result.Error.Definition);
        Assert.Empty(gateway.Calls);
    }

    [Fact]
    public async Task Reports_a_missing_image_as_not_found_with_the_patron_number()
    {
        var gateway = new FakePortraitStorageGateway
        {
            ReadResult = ReadPortraitGatewayResult.Failed(PortraitReadOutcome.NotFound),
        };

        var result = await new GetPatronPortraitUseCase(gateway).ExecuteAsync(
            new GetPatronPortraitRequest("42", PortraitSize.Thumbnail),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Same(PortraitErrorDefinitions.NotFound, result.Error.Definition);
        Assert.Equal(GetPatronPortraitUseCase.Operation, result.Error.Operation);
        Assert.Equal("42", result.Error.Metadata["id"]);
    }

    [Theory]
    [InlineData(PortraitReadOutcome.AuthenticationFailed, "portraits.storage_authentication_failed")]
    [InlineData(PortraitReadOutcome.Unavailable, "portraits.storage_unavailable")]
    public async Task Reports_each_storage_failure_with_its_own_definition(PortraitReadOutcome outcome, string code)
    {
        var gateway = new FakePortraitStorageGateway { ReadResult = ReadPortraitGatewayResult.Failed(outcome) };

        var result = await new GetPatronPortraitUseCase(gateway).ExecuteAsync(
            new GetPatronPortraitRequest("42", PortraitSize.Standard),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(code, result.Error.Definition.Code);
        Assert.False(result.Error.Definition.IsClientVisible);
        Assert.Empty(result.Error.Metadata);
    }
}
