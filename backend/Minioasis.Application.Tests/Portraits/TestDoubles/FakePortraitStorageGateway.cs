using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Portraits.Abstractions;
using Minioasis.Application.Portraits.Models;
using Minioasis.Application.Portraits.Outcomes;
using Minioasis.Application.Portraits.Results;

namespace Minioasis.Application.Tests.Portraits.TestDoubles;

/// <summary>
/// Answers each write with the next prepared outcome (or success when none is left) and records the calls in order.
/// </summary>
internal sealed class FakePortraitStorageGateway : IPortraitStorageGateway
{
    private readonly Queue<PortraitWriteOutcome> writeOutcomes = new();

    public ReadPortraitGatewayResult ReadResult { get; set; } = ReadPortraitGatewayResult.Failed(PortraitReadOutcome.NotFound);

    /// <summary>Every call, as "store standard 42", "read thumbnail 42", or "delete standard 42".</summary>
    public List<string> Calls { get; } = [];

    public List<PortraitImage> StoredImages { get; } = [];

    public CancellationToken LastCancellationToken
    {
        get; private set;
    }

    public FakePortraitStorageGateway ThenWrite(params PortraitWriteOutcome[] outcomes)
    {
        foreach (var outcome in outcomes)
        {
            writeOutcomes.Enqueue(outcome);
        }

        return this;
    }

    public Task<PortraitWriteOutcome> StoreAsync(PatronId patronId, PortraitImage image, CancellationToken cancellationToken)
    {
        Calls.Add($"store {image.Size.ToString().ToLowerInvariant()} {patronId}");
        StoredImages.Add(image);
        LastCancellationToken = cancellationToken;
        return Task.FromResult(NextWriteOutcome());
    }

    public Task<ReadPortraitGatewayResult> ReadAsync(PatronId patronId, PortraitSize size, CancellationToken cancellationToken)
    {
        Calls.Add($"read {size.ToString().ToLowerInvariant()} {patronId}");
        LastCancellationToken = cancellationToken;
        return Task.FromResult(ReadResult);
    }

    public Task<PortraitWriteOutcome> DeleteAsync(PatronId patronId, PortraitSize size, CancellationToken cancellationToken)
    {
        Calls.Add($"delete {size.ToString().ToLowerInvariant()} {patronId}");
        LastCancellationToken = cancellationToken;
        return Task.FromResult(NextWriteOutcome());
    }

    private PortraitWriteOutcome NextWriteOutcome() =>
        writeOutcomes.TryDequeue(out var outcome) ? outcome : PortraitWriteOutcome.Succeeded;
}
