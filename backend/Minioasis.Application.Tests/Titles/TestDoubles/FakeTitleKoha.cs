using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Results;

namespace Minioasis.Application.Tests.Titles.TestDoubles;

/// <summary>
/// The six gateways of the title capability, answering with what the test sets and recording each call.
/// </summary>
internal sealed class FakeTitleKoha :
    IListMaterialTypesGateway,
    IListLanguagesGateway,
    IAddTitleGateway,
    IListRecentTitlesGateway,
    IGetTitleGateway,
    IAddCopyGateway
{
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

    public ListGatewayResult<RecentTitle> RecentTitles { get; set; } = ListGatewayResult<RecentTitle>.Listed([]);

    public GetTitleGatewayResult GetTitleResult { get; set; } = GetTitleGatewayResult.Found(new StoredTitle(), []);

    public AddCopyGatewayResult AddCopyResult { get; set; } = AddCopyGatewayResult.Added(new StoredCopy(17, "B000123", null));

    public List<string> Calls { get; } = [];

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

    public int? RequestedCount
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

    public Task<ListGatewayResult<RecentTitle>> ListRecentTitlesAsync(int count, CancellationToken cancellationToken)
    {
        Calls.Add("listRecentTitles");
        RequestedCount = count;
        return Task.FromResult(RecentTitles);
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
}
