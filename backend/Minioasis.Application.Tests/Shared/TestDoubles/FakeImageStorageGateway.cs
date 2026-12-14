using Minioasis.Application.Shared.Files;
using Minioasis.Application.Shared.Images;

namespace Minioasis.Application.Tests.Shared.TestDoubles;

/// <summary>
/// Answers each write with the next prepared outcome (or success when none is left) and records the calls in order.
/// </summary>
internal sealed class FakeImageStorageGateway<TOwnerId> : IImageStorageGateway<TOwnerId>
    where TOwnerId : notnull
{
    private readonly Queue<FileWriteOutcome> writeOutcomes = new();

    public ReadFileGatewayResult ReadResult { get; set; } = ReadFileGatewayResult.Failed(FileReadOutcome.NotFound);

    /// <summary>Every call, as "store standard 42", "read thumbnail 42", or "delete standard 42".</summary>
    public List<string> Calls { get; } = [];

    /// <summary>The bytes of every stored image, in the order of the calls.</summary>
    public List<ReadOnlyMemory<byte>> StoredContents { get; } = [];

    public CancellationToken LastCancellationToken
    {
        get; private set;
    }

    public FakeImageStorageGateway<TOwnerId> ThenWrite(params FileWriteOutcome[] outcomes)
    {
        foreach (var outcome in outcomes)
        {
            writeOutcomes.Enqueue(outcome);
        }

        return this;
    }

    public Task<FileWriteOutcome> StoreAsync(
        TOwnerId ownerId,
        ImageSize size,
        ReadOnlyMemory<byte> content,
        CancellationToken cancellationToken)
    {
        Calls.Add($"store {Name(size)} {ownerId}");
        StoredContents.Add(content);
        LastCancellationToken = cancellationToken;
        return Task.FromResult(NextWriteOutcome());
    }

    public Task<ReadFileGatewayResult> ReadAsync(TOwnerId ownerId, ImageSize size, CancellationToken cancellationToken)
    {
        Calls.Add($"read {Name(size)} {ownerId}");
        LastCancellationToken = cancellationToken;
        return Task.FromResult(ReadResult);
    }

    public Task<FileWriteOutcome> DeleteAsync(TOwnerId ownerId, ImageSize size, CancellationToken cancellationToken)
    {
        Calls.Add($"delete {Name(size)} {ownerId}");
        LastCancellationToken = cancellationToken;
        return Task.FromResult(NextWriteOutcome());
    }

    private static string Name(ImageSize size) => size.ToString().ToLowerInvariant();

    private FileWriteOutcome NextWriteOutcome() =>
        writeOutcomes.TryDequeue(out var outcome) ? outcome : FileWriteOutcome.Succeeded;
}
