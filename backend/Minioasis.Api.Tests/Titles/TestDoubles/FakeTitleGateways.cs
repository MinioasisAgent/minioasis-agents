using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Results;
using System.Collections.Concurrent;

namespace Minioasis.Api.Tests.Titles.TestDoubles;

/// <summary>
/// The six gateways of the title capability, answering with what the test sets and recording each call.
/// </summary>
internal sealed class FakeTitleGateways :
    IListMaterialTypesGateway,
    IListLanguagesGateway,
    IAddTitleGateway,
    IListRecentTitlesGateway,
    IGetTitleGateway,
    IAddCopyGateway
{
    private readonly ConcurrentQueue<string> calls = new();

    public ListGatewayResult<CatalogueValue> MaterialTypes
    {
        get; set;
    } =
        ListGatewayResult<CatalogueValue>.Listed([new("MAG", "Magazine"), new("BK", "Book")]);

    public ListGatewayResult<CatalogueValue> Languages
    {
        get; set;
    } =
        ListGatewayResult<CatalogueValue>.Listed([new("eng", "English"), new("chi", "Chinese")]);

    public AddTitleGatewayResult AddTitleResult { get; set; } = AddTitleGatewayResult.Added(Title(42));

    public ListGatewayResult<RecentTitle> RecentTitles { get; set; } = ListGatewayResult<RecentTitle>.Listed([]);

    public GetTitleGatewayResult GetTitleResult { get; set; } = GetTitleGatewayResult.Found(new StoredTitle(), []);

    public AddCopyGatewayResult AddCopyResult { get; set; } = AddCopyGatewayResult.Added(new StoredCopy(17, "B000123", null));

    /// <summary>Every call, in order; empty when Koha was not called.</summary>
    public IReadOnlyList<string> Calls => [.. calls];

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
        calls.Enqueue("listMaterialTypes");
        return Task.FromResult(MaterialTypes);
    }

    public Task<ListGatewayResult<CatalogueValue>> ListLanguagesAsync(CancellationToken cancellationToken)
    {
        calls.Enqueue("listLanguages");
        return Task.FromResult(Languages);
    }

    public Task<AddTitleGatewayResult> AddTitleAsync(NewTitle title, CancellationToken cancellationToken)
    {
        calls.Enqueue("addTitle");
        SentTitle = title;
        return Task.FromResult(AddTitleResult);
    }

    public Task<ListGatewayResult<RecentTitle>> ListRecentTitlesAsync(int count, CancellationToken cancellationToken)
    {
        calls.Enqueue("listRecentTitles");
        return Task.FromResult(RecentTitles);
    }

    public Task<GetTitleGatewayResult> GetTitleAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        calls.Enqueue("getTitle");
        RequestedTitleId = titleId;
        return Task.FromResult(GetTitleResult);
    }

    public Task<AddCopyGatewayResult> AddCopyAsync(TitleId titleId, NewCopy copy, CancellationToken cancellationToken)
    {
        calls.Enqueue("addCopy");
        RequestedTitleId = titleId;
        SentCopy = copy;
        return Task.FromResult(AddCopyResult);
    }
}
