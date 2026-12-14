using Minioasis.Application.Shared.Files;
using Minioasis.Application.Shared.Images;

namespace Minioasis.Api.Tests.Shared.TestDoubles;

/// <summary>
/// Answers every write with <see cref="WriteOutcome"/> and every read with <see cref="ReadResult"/>, and records the
/// calls in order.
/// </summary>
internal sealed class FakeImageStorageGateway<TOwnerId> : IImageStorageGateway<TOwnerId>
    where TOwnerId : notnull
{
    public FileWriteOutcome WriteOutcome { get; set; } = FileWriteOutcome.Succeeded;

    public ReadFileGatewayResult ReadResult { get; set; } = ReadFileGatewayResult.Failed(FileReadOutcome.NotFound);

    /// <summary>Every call, as "store standard 42", "read thumbnail 42", or "delete standard 42".</summary>
    public List<string> Calls { get; } = [];

    /// <summary>The bytes of every stored image, in the order of the calls.</summary>
    public List<ReadOnlyMemory<byte>> StoredContents { get; } = [];

    public Task<FileWriteOutcome> StoreAsync(
        TOwnerId ownerId,
        ImageSize size,
        ReadOnlyMemory<byte> content,
        CancellationToken cancellationToken)
    {
        Calls.Add($"store {Name(size)} {ownerId}");
        StoredContents.Add(content);
        return Task.FromResult(WriteOutcome);
    }

    public Task<ReadFileGatewayResult> ReadAsync(TOwnerId ownerId, ImageSize size, CancellationToken cancellationToken)
    {
        Calls.Add($"read {Name(size)} {ownerId}");
        return Task.FromResult(ReadResult);
    }

    public Task<FileWriteOutcome> DeleteAsync(TOwnerId ownerId, ImageSize size, CancellationToken cancellationToken)
    {
        Calls.Add($"delete {Name(size)} {ownerId}");
        return Task.FromResult(WriteOutcome);
    }

    private static string Name(ImageSize size) => size.ToString().ToLowerInvariant();
}
