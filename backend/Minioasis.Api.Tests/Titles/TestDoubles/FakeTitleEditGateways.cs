using Minioasis.Application.Items.Abstractions;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Items.Responses;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using System.Collections.Concurrent;

namespace Minioasis.Api.Tests.Titles.TestDoubles;

/// <summary>
/// The gateways that editing and removing titles and copies use (brief 014), answering with what the test sets and
/// recording each call, the gateway of marking a copy as lost or found (brief 031) and of withdrawing it or putting it
/// back (brief 055), and the gateway of marking a copy as repaired (brief 044). The two lists come from <see cref="FakeTitleGateways"/>.
/// </summary>
internal sealed class FakeTitleEditGateways :
    IUpdateTitleGateway,
    IDeleteTitleGateway,
    IUpdateCopyGateway,
    IDeleteCopyGateway,
    IGetItemGateway,
    ICopyStatusGateway,
    ICopyDamagedGateway
{
    private readonly ConcurrentQueue<string> calls = new();

    /// <summary>The record that the read returns; <c>null</c> is a title that Koha does not have.</summary>
    public TitleRecord? TitleRecord { get; set; } = new(new StoredTitle { MaterialTypeId = "BK" }, "the record");

    public IReadOnlyList<CopyMaterialType> CopyMaterialTypes { get; set; } = [new(17, "MAG")];

    public DeleteTitleOutcome DeleteTitleResult { get; set; } = DeleteTitleOutcome.Deleted;

    public UpdateCopyOutcome UpdateCopyResult { get; set; } = UpdateCopyOutcome.Updated;

    public GetItemResponse? Item { get; set; } = new("17", "42", "B1", null);

    public DeleteCopyOutcome DeleteCopyResult { get; set; } = DeleteCopyOutcome.Deleted;

    /// <summary>The source that the read returns; <c>null</c> is a copy that Koha does not have.</summary>
    public CopySource? CopySource { get; set; } = new(null);

    /// <summary>The status that the read returns; <c>null</c> is a copy that Koha does not have.</summary>
    public IReadOnlyList<string>? CopyStatus { get; set; } = ["available"];

    /// <summary>Whether the copy is damaged; <c>null</c> is a copy that Koha does not have.</summary>
    public bool? CopyDamaged { get; set; } = true;

    /// <summary>Every call with the numbers it was given, in order; empty when Koha was not called.</summary>
    public IReadOnlyList<string> Calls => [.. calls];

    public NewTitle? SentTitle
    {
        get; private set;
    }

    public NewCopy? SentCopy
    {
        get; private set;
    }

    public Task<TitleRecord?> ReadTitleRecordAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        calls.Enqueue($"readTitleRecord {titleId}");
        return Task.FromResult(TitleRecord);
    }

    public Task UpdateTitleAsync(
        TitleId titleId,
        TitleRecord current,
        NewTitle title,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"updateTitle {titleId}");
        SentTitle = title;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<CopyMaterialType>> ListCopyMaterialTypesAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        calls.Enqueue($"listCopyMaterialTypes {titleId}");
        return Task.FromResult(CopyMaterialTypes);
    }

    public Task SetCopyMaterialTypeAsync(
        TitleId titleId,
        int copyId,
        string materialTypeId,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"setCopyMaterialType {titleId} {copyId} {materialTypeId}");
        return Task.CompletedTask;
    }

    public Task<DeleteTitleOutcome> DeleteTitleAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        calls.Enqueue($"deleteTitle {titleId}");
        return Task.FromResult(DeleteTitleResult);
    }

    public Task<UpdateCopyOutcome> UpdateCopyAsync(
        TitleId titleId,
        ItemId copyId,
        NewCopy copy,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"updateCopy {titleId} {copyId}");
        SentCopy = copy;
        return Task.FromResult(UpdateCopyResult);
    }

    public Task<CopySource?> ReadCopySourceAsync(TitleId titleId, ItemId copyId, CancellationToken cancellationToken)
    {
        calls.Enqueue($"readCopySource {titleId} {copyId}");
        return Task.FromResult(CopySource);
    }

    public Task<GetItemResponse?> GetItemAsync(ItemId itemId, CancellationToken cancellationToken)
    {
        calls.Enqueue($"getItem {itemId}");
        return Task.FromResult(Item);
    }

    public Task<DeleteCopyOutcome> DeleteCopyAsync(ItemId copyId, CancellationToken cancellationToken)
    {
        calls.Enqueue($"deleteCopy {copyId}");
        return Task.FromResult(DeleteCopyResult);
    }

    public Task<IReadOnlyList<string>?> ReadCopyStatusAsync(TitleId titleId, ItemId copyId, CancellationToken cancellationToken)
    {
        calls.Enqueue($"readCopyStatus {titleId} {copyId}");
        return Task.FromResult(CopyStatus);
    }

    public Task<bool> SetCopyLostAsync(TitleId titleId, ItemId copyId, bool lost, CancellationToken cancellationToken)
    {
        calls.Enqueue($"setCopyLost {titleId} {copyId} {(lost ? "lost" : "found")}");
        return Task.FromResult(true);
    }

    public Task<bool> SetCopyWithdrawnAsync(TitleId titleId, ItemId copyId, bool withdrawn, CancellationToken cancellationToken)
    {
        calls.Enqueue($"setCopyWithdrawn {titleId} {copyId} {(withdrawn ? "withdrawn" : "back")}");
        return Task.FromResult(true);
    }

    public Task<bool?> IsCopyDamagedAsync(TitleId titleId, ItemId copyId, CancellationToken cancellationToken)
    {
        calls.Enqueue($"isCopyDamaged {titleId} {copyId}");
        return Task.FromResult(CopyDamaged);
    }

    public Task<bool> ClearCopyDamagedAsync(TitleId titleId, ItemId copyId, CancellationToken cancellationToken)
    {
        calls.Enqueue($"clearCopyDamaged {titleId} {copyId}");
        return Task.FromResult(true);
    }
}
