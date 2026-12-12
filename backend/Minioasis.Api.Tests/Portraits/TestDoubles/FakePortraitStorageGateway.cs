using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Portraits.Abstractions;
using Minioasis.Application.Portraits.Models;
using Minioasis.Application.Portraits.Outcomes;
using Minioasis.Application.Portraits.Results;

namespace Minioasis.Api.Tests.Portraits.TestDoubles;

/// <summary>
/// Answers every write with <see cref="WriteOutcome"/> and every read with <see cref="ReadResult"/>, and records the
/// calls in order.
/// </summary>
internal sealed class FakePortraitStorageGateway : IPortraitStorageGateway
{
    public PortraitWriteOutcome WriteOutcome { get; set; } = PortraitWriteOutcome.Succeeded;

    public ReadPortraitGatewayResult ReadResult { get; set; } = ReadPortraitGatewayResult.Failed(PortraitReadOutcome.NotFound);

    /// <summary>Every call, as "store standard 42", "read thumbnail 42", or "delete standard 42".</summary>
    public List<string> Calls { get; } = [];

    public List<PortraitImage> StoredImages { get; } = [];

    public Task<PortraitWriteOutcome> StoreAsync(PatronId patronId, PortraitImage image, CancellationToken cancellationToken)
    {
        Calls.Add($"store {Name(image.Size)} {patronId}");
        StoredImages.Add(image);
        return Task.FromResult(WriteOutcome);
    }

    public Task<ReadPortraitGatewayResult> ReadAsync(PatronId patronId, PortraitSize size, CancellationToken cancellationToken)
    {
        Calls.Add($"read {Name(size)} {patronId}");
        return Task.FromResult(ReadResult);
    }

    public Task<PortraitWriteOutcome> DeleteAsync(PatronId patronId, PortraitSize size, CancellationToken cancellationToken)
    {
        Calls.Add($"delete {Name(size)} {patronId}");
        return Task.FromResult(WriteOutcome);
    }

    private static string Name(PortraitSize size) => size.ToString().ToLowerInvariant();
}
