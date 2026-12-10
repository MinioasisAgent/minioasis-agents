using Minioasis.Application.Items.Abstractions;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Items.Responses;
using Minioasis.Application.Items.Results;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Results;

namespace Minioasis.Application.Tests.Titles.TestDoubles;

/// <summary>
/// The gateways of the title capability, and the item gateway that removing a copy reads, answering with what the
/// test sets and recording each call.
/// </summary>
internal sealed class FakeTitleKoha :
    IListMaterialTypesGateway,
    IListLanguagesGateway,
    IAddTitleGateway,
    ISearchTitlesGateway,
    IGetTitleGateway,
    IAddCopyGateway,
    IUpdateTitleGateway,
    IDeleteTitleGateway,
    IUpdateCopyGateway,
    IDeleteCopyGateway,
    IGetItemGateway
{
    private readonly Queue<UpdateTitleOutcome> copyMaterialTypeOutcomes = new();

    public ListGatewayResult<CatalogueValue> MaterialTypes
    {
        get; set;
    } =
        ListGatewayResult<CatalogueValue>.Listed([new("BK", "Book"), new("MAG", "Magazine")]);

    public ListGatewayResult<CatalogueValue> Languages
    {
        get; set;
    } =
        ListGatewayResult<CatalogueValue>.Listed([new("chi", "Chinese"), new("eng", "English")]);

    public AddTitleGatewayResult AddTitleResult { get; set; } = AddTitleGatewayResult.Added(Title(42));

    /// <summary>The answers to the searches, in order. A search after the last one is answered with no titles.</summary>
    public Queue<ListGatewayResult<FoundTitle>> SearchResults { get; } = new();

    /// <summary>The search and the page of every search, in order.</summary>
    public List<(TitleSearch Search, ListPage Page)> Searches { get; } = [];

    public GetTitleGatewayResult GetTitleResult { get; set; } = GetTitleGatewayResult.Found(new StoredTitle(), []);

    public AddCopyGatewayResult AddCopyResult { get; set; } = AddCopyGatewayResult.Added(new StoredCopy(17, "B000123", null));

    public TitleRecordGatewayResult TitleRecordResult
    {
        get; set;
    } =
        TitleRecordGatewayResult.Found(new TitleRecord(new StoredTitle { MaterialTypeId = "BK" }, "the record"));

    public UpdateTitleOutcome UpdateTitleResult { get; set; } = UpdateTitleOutcome.Updated;

    public ListGatewayResult<CopyMaterialType> CopyMaterialTypes { get; set; } = ListGatewayResult<CopyMaterialType>.Listed([]);

    public DeleteTitleOutcome DeleteTitleResult { get; set; } = DeleteTitleOutcome.Deleted;

    public UpdateCopyOutcome UpdateCopyResult { get; set; } = UpdateCopyOutcome.Updated;

    public GetItemGatewayResult GetItemResult { get; set; } = GetItemGatewayResult.Found(new GetItemResponse("17", "42", "B1", null));

    public DeleteCopyOutcome DeleteCopyResult { get; set; } = DeleteCopyOutcome.Deleted;

    /// <summary>Every call, by name; a call that sets a copy's material type also names the copy and the type.</summary>
    public List<string> Calls { get; } = [];

    public TitleRecord? UpdatedRecord
    {
        get; private set;
    }

    public ItemId? RequestedCopyId
    {
        get; private set;
    }

    public NewTitle? SentTitle
    {
        get; private set;
    }

    public TitleId? RequestedTitleId
    {
        get; private set;
    }

    public NewCopy? SentCopy
    {
        get; private set;
    }

    public static TitleId Title(int id) =>
        TitleId.TryCreate(id, out var titleId) ? titleId : throw new ArgumentOutOfRangeException(nameof(id));

    public Task<ListGatewayResult<CatalogueValue>> ListMaterialTypesAsync(CancellationToken cancellationToken)
    {
        Calls.Add("listMaterialTypes");
        return Task.FromResult(MaterialTypes);
    }

    public Task<ListGatewayResult<CatalogueValue>> ListLanguagesAsync(CancellationToken cancellationToken)
    {
        Calls.Add("listLanguages");
        return Task.FromResult(Languages);
    }

    public Task<AddTitleGatewayResult> AddTitleAsync(NewTitle title, CancellationToken cancellationToken)
    {
        Calls.Add("addTitle");
        SentTitle = title;
        return Task.FromResult(AddTitleResult);
    }

    public Task<ListGatewayResult<FoundTitle>> SearchTitlesAsync(TitleSearch search, ListPage page, CancellationToken cancellationToken)
    {
        Calls.Add("searchTitles");
        Searches.Add((search, page));
        return Task.FromResult(SearchResults.TryDequeue(out var result) ? result : ListGatewayResult<FoundTitle>.Listed([]));
    }

    public Task<GetTitleGatewayResult> GetTitleAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        Calls.Add("getTitle");
        RequestedTitleId = titleId;
        return Task.FromResult(GetTitleResult);
    }

    public Task<AddCopyGatewayResult> AddCopyAsync(TitleId titleId, NewCopy copy, CancellationToken cancellationToken)
    {
        Calls.Add("addCopy");
        RequestedTitleId = titleId;
        SentCopy = copy;
        return Task.FromResult(AddCopyResult);
    }

    /// <summary>The outcomes of the next calls that set a copy's material type; a call after the last one succeeds.</summary>
    public FakeTitleKoha ThenSetCopyMaterialType(params UpdateTitleOutcome[] outcomes)
    {
        foreach (var outcome in outcomes)
        {
            copyMaterialTypeOutcomes.Enqueue(outcome);
        }

        return this;
    }

    public Task<TitleRecordGatewayResult> ReadTitleRecordAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        Calls.Add("readTitleRecord");
        RequestedTitleId = titleId;
        return Task.FromResult(TitleRecordResult);
    }

    public Task<UpdateTitleOutcome> UpdateTitleAsync(
        TitleId titleId,
        TitleRecord current,
        NewTitle title,
        CancellationToken cancellationToken)
    {
        Calls.Add("updateTitle");
        RequestedTitleId = titleId;
        UpdatedRecord = current;
        SentTitle = title;
        return Task.FromResult(UpdateTitleResult);
    }

    public Task<ListGatewayResult<CopyMaterialType>> ListCopyMaterialTypesAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        Calls.Add("listCopyMaterialTypes");
        return Task.FromResult(CopyMaterialTypes);
    }

    public Task<UpdateTitleOutcome> SetCopyMaterialTypeAsync(
        TitleId titleId,
        int copyId,
        string materialTypeId,
        CancellationToken cancellationToken)
    {
        Calls.Add($"setCopyMaterialType {copyId} {materialTypeId}");
        return Task.FromResult(copyMaterialTypeOutcomes.TryDequeue(out var outcome) ? outcome : UpdateTitleOutcome.Updated);
    }

    public Task<DeleteTitleOutcome> DeleteTitleAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        Calls.Add("deleteTitle");
        RequestedTitleId = titleId;
        return Task.FromResult(DeleteTitleResult);
    }

    public Task<UpdateCopyOutcome> UpdateCopyAsync(
        TitleId titleId,
        ItemId copyId,
        NewCopy copy,
        CancellationToken cancellationToken)
    {
        Calls.Add("updateCopy");
        RequestedTitleId = titleId;
        RequestedCopyId = copyId;
        SentCopy = copy;
        return Task.FromResult(UpdateCopyResult);
    }

    public Task<GetItemGatewayResult> GetItemAsync(ItemId itemId, CancellationToken cancellationToken)
    {
        Calls.Add("getItem");
        RequestedCopyId = itemId;
        return Task.FromResult(GetItemResult);
    }

    public Task<DeleteCopyOutcome> DeleteCopyAsync(ItemId copyId, CancellationToken cancellationToken)
    {
        Calls.Add("deleteCopy");
        RequestedCopyId = copyId;
        return Task.FromResult(DeleteCopyResult);
    }
}
