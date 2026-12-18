using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Generated.Biblios;
using Minioasis.Koha.Generated.Biblios.Contracts;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// Reads a title's record as MARC-in-JSON (<c>getBiblio</c>), writes it back with Minioasis's own fields changed
/// (<c>updateBiblio</c>), reads the item types of its items (<c>getBiblioItems</c>), and sets the item type of one item
/// (<c>updateBiblioItem</c>). Koha's answers are translated here (brief 014, rule 8; ER-010), and each write is
/// sent one time and never again (EX-010).
/// </summary>
/// <remarks>
/// The two MARC-in-JSON requests are built here and not by a generated client, because Koha's contract gives
/// <c>getBiblio</c> no response schema and <c>updateBiblio</c> no request body. They go through the same
/// <see cref="HttpClient"/> and handlers as the generated clients, to the paths of those operations in
/// <c>contracts/official_koha_openapi.json</c> (brief 013, part 3; EX-001).
/// </remarks>
internal sealed class KohaUpdateTitleAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaUpdateTitleAdapter> logger) : IUpdateTitleGateway
{
    /// <summary>Koha's page size that returns every entry; Koha otherwise returns 20 (brief 013, part 3).</summary>
    private const int EveryEntry = -1;

    public async Task<TitleRecord?> ReadTitleRecordAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(titleId);

        using var request = new HttpRequestMessage(HttpMethod.Get, BiblioUri(titleId));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(KohaMarcTitleRecord.MediaType));

        using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        if (status == 404 && HasNotFoundCode(answer))
        {
            return null;
        }

        if (status != 200)
        {
            throw KohaFailures.Status(logger, Operation("getBiblio", titleId), status);
        }

        return answer is not null && KohaMarcTitleRecord.Read(answer.RootElement) is { } fields
            ? new TitleRecord(fields, answer.RootElement.GetRawText())
            : throw KohaFailures.InvalidAnswer(logger, Operation("getBiblio", titleId), status);
    }

    public async Task UpdateTitleAsync(
        TitleId titleId,
        TitleRecord current,
        NewTitle title,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(titleId);
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(title);

        using var content = new ByteArrayContent(KohaMarcTitleRecord.Update(current.Source, title));
        content.Headers.ContentType = new MediaTypeHeaderValue(KohaMarcTitleRecord.MediaType);
        using var request = new HttpRequestMessage(HttpMethod.Put, BiblioUri(titleId)) { Content = content };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        if (status != 200)
        {
            throw KohaFailures.Status(logger, Operation("updateBiblio", titleId), status);
        }
    }

    public async Task<IReadOnlyList<CopyMaterialType>> ListCopyMaterialTypesAsync(
        TitleId titleId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(titleId);

        try
        {
            var items = await CreateClient().GetBiblioItemsAsync(
                titleId.Value,
                _match: null,
                _order_by: null,
                _page: null,
                _per_page: EveryEntry,
                q: null,
                x_koha_request_id: null,
                bookable: null,
                group_by_status: null,
                cancellationToken);

            var copies = new List<CopyMaterialType>();
            foreach (var item in items)
            {
                if (item is null || item.Item_id <= 0)
                {
                    throw KohaFailures.InvalidAnswer(logger, Operation("getBiblioItems", titleId), 200);
                }

                copies.Add(new CopyMaterialType(item.Item_id, item.Item_type_id));
            }

            return copies;
        }
        catch (KohaServiceException exception)
        {
            throw KohaFailures.Status(logger, Operation("getBiblioItems", titleId), exception.StatusCode);
        }
    }

    /// <summary>
    /// Sends <c>{"item_type_id": …}</c> and nothing else: the serializer settings of the generated client leave out
    /// every property that is not set (<see cref="KohaCopySerializerSettings"/>), and Koha keeps every value that the
    /// request does not name (brief 014, part 4).
    /// </summary>
    public async Task SetCopyMaterialTypeAsync(
        TitleId titleId,
        int copyId,
        string materialTypeId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(titleId);
        ArgumentException.ThrowIfNullOrEmpty(materialTypeId);

        try
        {
            await CreateClient().UpdateBiblioItemAsync(
                titleId.Value,
                copyId,
                new Item { Item_type_id = materialTypeId },
                cancellationToken);
        }
        catch (KohaServiceException exception)
        {
            throw KohaFailures.Status(logger, Operation("updateBiblioItem", titleId), exception.StatusCode);
        }
    }

    private GeneratedKohaBiblioClient CreateClient() =>
        new(httpClientFactory.CreateClient(KohaClientNames.Api))
        {
            BaseUrl = options.Value.ApiBaseAddress.AbsoluteUri
        };

    private Uri BiblioUri(TitleId titleId) =>
        new(options.Value.ApiBaseAddress, "biblios/" + titleId.Value.ToString(CultureInfo.InvariantCulture));

    /// <summary>A 404 is "not found" only when its body has <c>error_code</c> <c>not_found</c> (brief 001, part 3).</summary>
    private static bool HasNotFoundCode(JsonDocument? answer) =>
        answer?.RootElement is { ValueKind: JsonValueKind.Object } root
        && ReadableJson.Text(ReadableJson.Properties(root), "error_code") == "not_found";

    private static string Operation(string kohaOperation, TitleId titleId) =>
        $"{kohaOperation} in titles.update for title {titleId}";
}
