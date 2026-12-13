using Minioasis.Application.Items.Abstractions;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Items.Responses;
using Minioasis.Application.Items.Results;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Results;
using System.Collections.Concurrent;

namespace Minioasis.Api.Tests.Titles.TestDoubles;

/// <summary>
/// The gateways that editing and removing titles and copies use (brief 014), answering with what the test sets and
/// recording each call, and the gateway of marking a copy as lost or found (brief 031). The two lists come from <see cref="FakeTitleGateways"/>.
/// </summary>
internal sealed class FakeTitleEditGateways :
    IUpdateTitleGateway,
    IDeleteTitleGateway,
    IUpdateCopyGateway,
    IDeleteCopyGateway,
    IGetItemGateway,
    ICopyLostGateway
{
    private readonly ConcurrentQueue<string> calls = new();

    public TitleRecordGatewayResult TitleRecordResult
    {
        get; set;
    } =
        TitleRecordGatewayResult.Found(new TitleRecord(new StoredTitle { MaterialTypeId = "BK" }, "the record"));

    public UpdateTitleOutcome UpdateTitleResult { get; set; } = UpdateTitleOutcome.Updated;

    public ListGatewayResult<CopyMaterialType> CopyMaterialTypes
    {
        get; set;
    } =
        ListGatewayResult<CopyMaterialType>.Listed([new(17, "MAG")]);

    public DeleteTitleOutcome DeleteTitleResult { get; set; } = DeleteTitleOutcome.Deleted;

    public UpdateCopyOutcome UpdateCopyResult { get; set; } = UpdateCopyOutcome.Updated;

    public GetItemGatewayResult GetItemResult { get; set; } = GetItemGatewayResult.Found(new GetItemResponse("17", "42", "B1", null));

    public DeleteCopyOutcome DeleteCopyResult { get; set; } = DeleteCopyOutcome.Deleted;

    public CopySourceGatewayResult CopySourceResult { get; set; } = CopySourceGatewayResult.Found(null);

    public CopyStatusGatewayResult CopyStatusResult { get; set; } = CopyStatusGatewayResult.Found(["available"]);

    public SetCopyLostOutcome SetCopyLostResult { get; set; } = SetCopyLostOutcome.Changed;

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

    public Task<TitleRecordGatewayResult> ReadTitleRecordAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        calls.Enqueue($"readTitleRecord {titleId}");
        return Task.FromResult(TitleRecordResult);
    }

    public Task<UpdateTitleOutcome> UpdateTitleAsync(
        TitleId titleId,
        TitleRecord current,
        NewTitle title,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"updateTitle {titleId}");
        SentTitle = title;
        return Task.FromResult(UpdateTitleResult);
    }

    public Task<ListGatewayResult<CopyMaterialType>> ListCopyMaterialTypesAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        calls.Enqueue($"listCopyMaterialTypes {titleId}");
        return Task.FromResult(CopyMaterialTypes);
    }

    public Task<UpdateTitleOutcome> SetCopyMaterialTypeAsync(
        TitleId titleId,
        int copyId,
        string materialTypeId,
        CancellationToken cancellationToken)
    {
        calls.Enqueue($"setCopyMaterialType {titleId} {copyId} {materialTypeId}");
        return Task.FromResult(UpdateTitleOutcome.Updated);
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

    public Task<CopySourceGatewayResult> ReadCopySourceAsync(TitleId titleId, ItemId copyId, CancellationToken cancellationToken)
    {
        calls.Enqueue($"readCopySource {titleId} {copyId}");
        return Task.FromResult(CopySourceResult);
    }

    public Task<GetItemGatewayResult> GetItemAsync(ItemId itemId, CancellationToken cancellationToken)
    {
        calls.Enqueue($"getItem {itemId}");
        return Task.FromResult(GetItemResult);
    }

    public Task<DeleteCopyOutcome> DeleteCopyAsync(ItemId copyId, CancellationToken cancellationToken)
    {
        calls.Enqueue($"deleteCopy {copyId}");
        return Task.FromResult(DeleteCopyResult);
    }

    public Task<CopyStatusGatewayResult> ReadCopyStatusAsync(TitleId titleId, ItemId copyId, CancellationToken cancellationToken)
    {
        calls.Enqueue($"readCopyStatus {titleId} {copyId}");
        return Task.FromResult(CopyStatusResult);
    }

    public Task<SetCopyLostOutcome> SetCopyLostAsync(TitleId titleId, ItemId copyId, bool lost, CancellationToken cancellationToken)
    {
        calls.Enqueue($"setCopyLost {titleId} {copyId} {(lost ? "lost" : "found")}");
        return Task.FromResult(SetCopyLostResult);
    }
}
