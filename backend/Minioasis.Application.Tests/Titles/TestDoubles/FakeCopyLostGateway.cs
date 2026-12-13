using Minioasis.Application.Items.Models;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Results;

namespace Minioasis.Application.Tests.Titles.TestDoubles;

/// <summary>The gateway of marking a copy as lost or as found, answering with what the test sets and recording each call.</summary>
internal sealed class FakeCopyLostGateway : ICopyLostGateway
{
    public CopyStatusGatewayResult Status { get; set; } = CopyStatusGatewayResult.Found(["available"]);

    public SetCopyLostOutcome SetResult { get; set; } = SetCopyLostOutcome.Changed;

    /// <summary>Every call: "read 42/17", or "set 42/17 lost" or "set 42/17 found".</summary>
    public List<string> Calls { get; } = [];

    public Task<CopyStatusGatewayResult> ReadCopyStatusAsync(TitleId titleId, ItemId copyId, CancellationToken cancellationToken)
    {
        Calls.Add($"read {titleId}/{copyId}");
        return Task.FromResult(Status);
    }

    public Task<SetCopyLostOutcome> SetCopyLostAsync(TitleId titleId, ItemId copyId, bool lost, CancellationToken cancellationToken)
    {
        Calls.Add($"set {titleId}/{copyId} {(lost ? "lost" : "found")}");
        return Task.FromResult(SetResult);
    }
}
