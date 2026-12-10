using Minioasis.Application.Portraits.Errors;
using Minioasis.Application.Portraits.Outcomes;
using Minioasis.Application.Portraits.Requests;
using Minioasis.Application.Portraits.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Tests.Portraits.TestDoubles;
using Minioasis.Application.Tests.Shared.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Portraits.UseCases;

public sealed class StorePatronPortraitUseCaseTests
{
    private static readonly byte[] Standard = WebPBytes.WebP(102_400, fill: 1);
    private static readonly byte[] Thumbnail = WebPBytes.WebP(10_240, fill: 2);

    [Fact]
    public async Task Rule_3_stores_the_standard_image_then_the_thumbnail_with_their_bytes_unchanged()
    {
        var gateway = new FakePortraitStorageGateway();
        using var cancellation = new CancellationTokenSource();

        var result = await new StorePatronPortraitUseCase(gateway).ExecuteAsync(
            new StorePatronPortraitRequest("42", Standard, Thumbnail),
            cancellation.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal("42", result.Value.Id);
        Assert.Equal(["store standard 42", "store thumbnail 42"], gateway.Calls);
        Assert.Equal(Standard, gateway.StoredImages[0].Content.ToArray());
        Assert.Equal(Thumbnail, gateway.StoredImages[1].Content.ToArray());
        Assert.Equal(cancellation.Token, gateway.LastCancellationToken);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("007")]
    [InlineData("abc")]
    [InlineData("-1")]
    [InlineData("2147483648")]
    public async Task Rule_1_rejects_an_invalid_identifier_without_calling_the_storage(string? id)
    {
        var gateway = new FakePortraitStorageGateway();

        var result = await new StorePatronPortraitUseCase(gateway).ExecuteAsync(
            new StorePatronPortraitRequest(id, Standard, Thumbnail),
            TestContext.Current.CancellationToken);

        AssertFailure(result.Error, PortraitErrorDefinitions.InvalidIdentifier);
        Assert.Empty(gateway.Calls);
    }

    [Fact]
    public async Task Rule_1_accepts_the_largest_patron_number()
    {
        var gateway = new FakePortraitStorageGateway();

        var result = await new StorePatronPortraitUseCase(gateway).ExecuteAsync(
            new StorePatronPortraitRequest("2147483647", Standard, Thumbnail),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(["store standard 2147483647", "store thumbnail 2147483647"], gateway.Calls);
    }

    [Fact]
    public async Task Reports_an_invalid_identifier_before_a_body_without_the_two_parts()
    {
        var result = await new StorePatronPortraitUseCase(new FakePortraitStorageGateway()).ExecuteAsync(
            new StorePatronPortraitRequest("x", null, null),
            TestContext.Current.CancellationToken);

        AssertFailure(result.Error, PortraitErrorDefinitions.InvalidIdentifier);
    }

    [Fact]
    public async Task Rejects_a_body_without_the_two_parts_without_calling_the_storage()
    {
        var gateway = new FakePortraitStorageGateway();

        var result = await new StorePatronPortraitUseCase(gateway).ExecuteAsync(
            new StorePatronPortraitRequest("42", null, null),
            TestContext.Current.CancellationToken);

        AssertFailure(result.Error, PortraitErrorDefinitions.InvalidRequest);
        Assert.Empty(gateway.Calls);
    }

    public static TheoryData<byte[], byte[]> InvalidPhotos => new()
    {
        { WebPBytes.WebP(102_401), Thumbnail },
        { Standard, WebPBytes.WebP(10_241) },
        { WebPBytes.WebP(204_800), Thumbnail },
        { [], Thumbnail },
        { Standard, [] },
        { "not a photo at all"u8.ToArray(), Thumbnail },
        { Standard, "not a photo at all"u8.ToArray() },
    };

    [Theory]
    [MemberData(nameof(InvalidPhotos))]
    public async Task Rule_2_rejects_an_invalid_part_and_stores_nothing(byte[] standard, byte[] thumbnail)
    {
        var gateway = new FakePortraitStorageGateway();

        var result = await new StorePatronPortraitUseCase(gateway).ExecuteAsync(
            new StorePatronPortraitRequest("42", standard, thumbnail),
            TestContext.Current.CancellationToken);

        AssertFailure(result.Error, PortraitErrorDefinitions.InvalidPhoto);
        Assert.Empty(gateway.Calls);
    }

    [Theory]
    [InlineData(PortraitWriteOutcome.AuthenticationFailed)]
    [InlineData(PortraitWriteOutcome.Unavailable)]
    public async Task Stops_after_a_failed_standard_image_without_storing_the_thumbnail(PortraitWriteOutcome outcome)
    {
        var gateway = new FakePortraitStorageGateway().ThenWrite(outcome);

        var result = await new StorePatronPortraitUseCase(gateway).ExecuteAsync(
            new StorePatronPortraitRequest("42", Standard, Thumbnail),
            TestContext.Current.CancellationToken);

        AssertFailure(result.Error, ExpectedDefinition(outcome));
        Assert.Equal(["store standard 42"], gateway.Calls);
    }

    [Theory]
    [InlineData(PortraitWriteOutcome.AuthenticationFailed)]
    [InlineData(PortraitWriteOutcome.Unavailable)]
    public async Task Rule_4_reports_a_failed_thumbnail_after_the_standard_image_was_stored(PortraitWriteOutcome outcome)
    {
        var gateway = new FakePortraitStorageGateway().ThenWrite(PortraitWriteOutcome.Succeeded, outcome);

        var result = await new StorePatronPortraitUseCase(gateway).ExecuteAsync(
            new StorePatronPortraitRequest("42", Standard, Thumbnail),
            TestContext.Current.CancellationToken);

        AssertFailure(result.Error, ExpectedDefinition(outcome));
        Assert.Equal(["store standard 42", "store thumbnail 42"], gateway.Calls);
    }

    [Fact]
    public async Task Rule_4_completes_the_change_when_the_same_request_is_sent_again_after_a_half_way_failure()
    {
        var gateway = new FakePortraitStorageGateway().ThenWrite(PortraitWriteOutcome.Succeeded, PortraitWriteOutcome.Unavailable);
        var useCase = new StorePatronPortraitUseCase(gateway);
        var request = new StorePatronPortraitRequest("42", Standard, Thumbnail);

        var first = await useCase.ExecuteAsync(request, TestContext.Current.CancellationToken);
        var second = await useCase.ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.False(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.Equal(
            ["store standard 42", "store thumbnail 42", "store standard 42", "store thumbnail 42"],
            gateway.Calls);
    }

    private static ApplicationErrorDefinition ExpectedDefinition(PortraitWriteOutcome outcome) =>
        outcome == PortraitWriteOutcome.AuthenticationFailed
            ? PortraitErrorDefinitions.StorageAuthenticationFailed
            : PortraitErrorDefinitions.StorageUnavailable;

    private static void AssertFailure(ApplicationError? error, ApplicationErrorDefinition expected)
    {
        Assert.NotNull(error);
        Assert.Same(expected, error.Definition);
        Assert.Equal(StorePatronPortraitUseCase.Operation, error.Operation);
        Assert.Empty(error.Metadata);
    }
}
