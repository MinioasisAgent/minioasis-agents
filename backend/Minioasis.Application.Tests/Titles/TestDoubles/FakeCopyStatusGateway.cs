using Minioasis.Application.Items.Models;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Tests.Titles.TestDoubles;

/// <summary>
/// The gateway of marking a copy as lost or as found and of withdrawing it or putting it back, answering with what the
/// test sets and recording each call.
/// </summary>
internal sealed class FakeCopyStatusGateway : ICopyStatusGateway
{
    /// <summary>The status codes of the copy, or <see langword="null"/> when the title has no such copy.</summary>
    public IReadOnlyList<string>? Status { get; set; } = ["available"];

    /// <summary>Whether the write finds the copy.</summary>
    public bool SetFindsCopy { get; set; } = true;

    /// <summary>Every call: "read 42/17", or "set 42/17 " with "lost", "found", "withdrawn", or "back".</summary>
    public List<string> Calls { get; } = [];

    public Task<IReadOnlyList<string>?> ReadCopyStatusAsync(TitleId titleId, ItemId copyId, CancellationToken cancellationToken)
    {
        Calls.Add($"read {titleId}/{copyId}");
        return Task.FromResult(Status);
    }

    public Task<bool> SetCopyLostAsync(TitleId titleId, ItemId copyId, bool lost, CancellationToken cancellationToken)
    {
        Calls.Add($"set {titleId}/{copyId} {(lost ? "lost" : "found")}");
        return Task.FromResult(SetFindsCopy);
    }

    public Task<bool> SetCopyWithdrawnAsync(TitleId titleId, ItemId copyId, bool withdrawn, CancellationToken cancellationToken)
    {
        Calls.Add($"set {titleId}/{copyId} {(withdrawn ? "withdrawn" : "back")}");
        return Task.FromResult(SetFindsCopy);
    }
}
