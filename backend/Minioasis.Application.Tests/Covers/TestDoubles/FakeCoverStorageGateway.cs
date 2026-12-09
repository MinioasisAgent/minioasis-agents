using Minioasis.Application.Covers.Abstractions;
using Minioasis.Application.Covers.Models;
using Minioasis.Application.Covers.Outcomes;
using Minioasis.Application.Covers.Results;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Tests.Covers.TestDoubles;

/// <summary>
/// Answers each call with the next prepared outcome (or success when none is left) and records the calls in order.
/// </summary>
internal sealed class FakeCoverStorageGateway : ICoverStorageGateway
{
    private readonly Queue<CoverWriteOutcome> writeOutcomes = new();

    public ReadCoverGatewayResult ReadResult { get; set; } = ReadCoverGatewayResult.Failed(CoverReadOutcome.NotFound);

    /// <summary>Every call, as "store standard 42", "read thumbnail 42", or "delete standard 42".</summary>
    public List<string> Calls { get; } = [];

    public List<CoverImage> StoredImages { get; } = [];

    public CancellationToken LastCancellationToken
    {
        get; private set;
    }

    public FakeCoverStorageGateway ThenWrite(params CoverWriteOutcome[] outcomes)
    {
        foreach (var outcome in outcomes)
        {
            writeOutcomes.Enqueue(outcome);
        }

        return this;
    }

    public Task<CoverWriteOutcome> StoreAsync(TitleId titleId, CoverImage image, CancellationToken cancellationToken)
    {
        Calls.Add($"store {image.Size.ToString().ToLowerInvariant()} {titleId}");
        StoredImages.Add(image);
        LastCancellationToken = cancellationToken;
        return Task.FromResult(NextWriteOutcome());
    }

    public Task<ReadCoverGatewayResult> ReadAsync(TitleId titleId, CoverSize size, CancellationToken cancellationToken)
    {
        Calls.Add($"read {size.ToString().ToLowerInvariant()} {titleId}");
        LastCancellationToken = cancellationToken;
        return Task.FromResult(ReadResult);
    }

    public Task<CoverWriteOutcome> DeleteAsync(TitleId titleId, CoverSize size, CancellationToken cancellationToken)
    {
        Calls.Add($"delete {size.ToString().ToLowerInvariant()} {titleId}");
        LastCancellationToken = cancellationToken;
        return Task.FromResult(NextWriteOutcome());
    }

    private CoverWriteOutcome NextWriteOutcome() =>
        writeOutcomes.TryDequeue(out var outcome) ? outcome : CoverWriteOutcome.Succeeded;
}
