using Minioasis.Application.Items.Models;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Tests.Titles.TestDoubles;

/// <summary>The gateway of marking a copy as repaired, answering with what the test sets and recording each call.</summary>
internal sealed class FakeCopyDamagedGateway : ICopyDamagedGateway
{
    /// <summary>Whether the copy is damaged, or <see langword="null"/> when the title has no such copy.</summary>
    public bool? Damaged { get; set; } = true;

    /// <summary>Whether the write finds the copy.</summary>
    public bool ClearFindsCopy { get; set; } = true;

    /// <summary>Every call: "read 42/17" or "clear 42/17".</summary>
    public List<string> Calls { get; } = [];

    public Task<bool?> IsCopyDamagedAsync(TitleId titleId, ItemId copyId, CancellationToken cancellationToken)
    {
        Calls.Add($"read {titleId}/{copyId}");
        return Task.FromResult(Damaged);
    }

    public Task<bool> ClearCopyDamagedAsync(TitleId titleId, ItemId copyId, CancellationToken cancellationToken)
    {
        Calls.Add($"clear {titleId}/{copyId}");
        return Task.FromResult(ClearFindsCopy);
    }
}
