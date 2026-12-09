using Minioasis.Application.Covers.Abstractions;
using Minioasis.Application.Covers.Models;
using Minioasis.Application.Covers.Outcomes;
using Minioasis.Application.Covers.Results;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Api.Tests.Covers.TestDoubles;

/// <summary>
/// Answers every write with <see cref="WriteOutcome"/> and every read with <see cref="ReadResult"/>, and records the
/// calls in order.
/// </summary>
internal sealed class FakeCoverStorageGateway : ICoverStorageGateway
{
    public CoverWriteOutcome WriteOutcome { get; set; } = CoverWriteOutcome.Succeeded;

    public ReadCoverGatewayResult ReadResult { get; set; } = ReadCoverGatewayResult.Failed(CoverReadOutcome.NotFound);

    /// <summary>Every call, as "store standard 42", "read thumbnail 42", or "delete standard 42".</summary>
    public List<string> Calls { get; } = [];

    public List<CoverImage> StoredImages { get; } = [];

    public Task<CoverWriteOutcome> StoreAsync(TitleId titleId, CoverImage image, CancellationToken cancellationToken)
    {
        Calls.Add($"store {Name(image.Size)} {titleId}");
        StoredImages.Add(image);
        return Task.FromResult(WriteOutcome);
    }

    public Task<ReadCoverGatewayResult> ReadAsync(TitleId titleId, CoverSize size, CancellationToken cancellationToken)
    {
        Calls.Add($"read {Name(size)} {titleId}");
        return Task.FromResult(ReadResult);
    }

    public Task<CoverWriteOutcome> DeleteAsync(TitleId titleId, CoverSize size, CancellationToken cancellationToken)
    {
        Calls.Add($"delete {Name(size)} {titleId}");
        return Task.FromResult(WriteOutcome);
    }

    private static string Name(CoverSize size) => size.ToString().ToLowerInvariant();
}
