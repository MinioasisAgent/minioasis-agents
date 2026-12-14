using Minioasis.Application.Covers.Errors;
using Minioasis.Application.Covers.Requests;
using Minioasis.Application.Covers.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Files;
using Minioasis.Application.Tests.Shared.TestDoubles;
using Minioasis.Application.Titles.Models;
using Xunit;

namespace Minioasis.Application.Tests.Covers.UseCases;

public sealed class StoreTitleCoverUseCaseTests
{
    private static readonly byte[] Standard = WebPBytes.WebP(204_800, fill: 1);
    private static readonly byte[] Thumbnail = WebPBytes.WebP(20_480, fill: 2);

    [Fact]
    public async Task Stores_the_standard_image_then_the_thumbnail_with_their_bytes_unchanged()
    {
        var gateway = new FakeImageStorageGateway<TitleId>();
        using var cancellation = new CancellationTokenSource();

        var result = await new StoreTitleCoverUseCase(gateway).ExecuteAsync(
            new StoreTitleCoverRequest("42", Standard, Thumbnail),
            cancellation.Token);

        Assert.True(result.IsSuccess);
        Assert.Equal("42", result.Value.Id);
        Assert.Equal(["store standard 42", "store thumbnail 42"], gateway.Calls);
        Assert.Equal(Standard, gateway.StoredContents[0].ToArray());
        Assert.Equal(Thumbnail, gateway.StoredContents[1].ToArray());
        Assert.Equal(cancellation.Token, gateway.LastCancellationToken);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("007")]
    [InlineData("abc")]
    [InlineData("2147483648")]
    public async Task Rule_1_rejects_an_invalid_identifier_without_calling_the_storage(string? id)
    {
        var gateway = new FakeImageStorageGateway<TitleId>();

        var result = await new StoreTitleCoverUseCase(gateway).ExecuteAsync(
            new StoreTitleCoverRequest(id, Standard, Thumbnail),
            TestContext.Current.CancellationToken);

        AssertFailure(result.Error, CoverErrorDefinitions.InvalidIdentifier);
        Assert.Empty(gateway.Calls);
    }

    [Fact]
    public async Task Reports_an_invalid_identifier_before_a_body_without_the_two_parts()
    {
        var result = await new StoreTitleCoverUseCase(new FakeImageStorageGateway<TitleId>()).ExecuteAsync(
            new StoreTitleCoverRequest("x", null, null),
            TestContext.Current.CancellationToken);

        AssertFailure(result.Error, CoverErrorDefinitions.InvalidIdentifier);
    }

    [Fact]
    public async Task Rejects_a_body_without_the_two_parts_without_calling_the_storage()
    {
        var gateway = new FakeImageStorageGateway<TitleId>();

        var result = await new StoreTitleCoverUseCase(gateway).ExecuteAsync(
            new StoreTitleCoverRequest("42", null, null),
            TestContext.Current.CancellationToken);

        AssertFailure(result.Error, CoverErrorDefinitions.InvalidRequest);
        Assert.Empty(gateway.Calls);
    }

    public static TheoryData<byte[], byte[]> InvalidPhotos => new()
    {
        { WebPBytes.WebP(204_801), Thumbnail },
        { Standard, WebPBytes.WebP(20_481) },
        { [], Thumbnail },
        { Standard, [] },
        { "not a photo at all"u8.ToArray(), Thumbnail },
        { Standard, "not a photo at all"u8.ToArray() },
    };

    [Theory]
    [MemberData(nameof(InvalidPhotos))]
    public async Task Rule_2_rejects_an_invalid_part_and_stores_nothing(byte[] standard, byte[] thumbnail)
    {
        var gateway = new FakeImageStorageGateway<TitleId>();

        var result = await new StoreTitleCoverUseCase(gateway).ExecuteAsync(
            new StoreTitleCoverRequest("42", standard, thumbnail),
            TestContext.Current.CancellationToken);

        AssertFailure(result.Error, CoverErrorDefinitions.InvalidPhoto);
        Assert.Empty(gateway.Calls);
    }

    [Theory]
    [InlineData(FileWriteOutcome.AuthenticationFailed)]
    [InlineData(FileWriteOutcome.Unavailable)]
    public async Task Stops_after_a_failed_standard_image_without_storing_the_thumbnail(FileWriteOutcome outcome)
    {
        var gateway = new FakeImageStorageGateway<TitleId>().ThenWrite(outcome);

        var result = await new StoreTitleCoverUseCase(gateway).ExecuteAsync(
            new StoreTitleCoverRequest("42", Standard, Thumbnail),
            TestContext.Current.CancellationToken);

        AssertFailure(result.Error, ExpectedDefinition(outcome));
        Assert.Equal(["store standard 42"], gateway.Calls);
    }

    [Theory]
    [InlineData(FileWriteOutcome.AuthenticationFailed)]
    [InlineData(FileWriteOutcome.Unavailable)]
    public async Task Rule_6_reports_a_failed_thumbnail_after_the_standard_image_was_stored(FileWriteOutcome outcome)
    {
        var gateway = new FakeImageStorageGateway<TitleId>().ThenWrite(FileWriteOutcome.Succeeded, outcome);

        var result = await new StoreTitleCoverUseCase(gateway).ExecuteAsync(
            new StoreTitleCoverRequest("42", Standard, Thumbnail),
            TestContext.Current.CancellationToken);

        AssertFailure(result.Error, ExpectedDefinition(outcome));
        Assert.Equal(["store standard 42", "store thumbnail 42"], gateway.Calls);
    }

    private static ApplicationErrorDefinition ExpectedDefinition(FileWriteOutcome outcome) =>
        outcome == FileWriteOutcome.AuthenticationFailed
            ? CoverErrorDefinitions.StorageAuthenticationFailed
            : CoverErrorDefinitions.StorageUnavailable;

    private static void AssertFailure(ApplicationError? error, ApplicationErrorDefinition expected)
    {
        Assert.NotNull(error);
        Assert.Same(expected, error.Definition);
        Assert.Equal(StoreTitleCoverUseCase.Operation, error.Operation);
        Assert.Empty(error.Metadata);
    }
}
