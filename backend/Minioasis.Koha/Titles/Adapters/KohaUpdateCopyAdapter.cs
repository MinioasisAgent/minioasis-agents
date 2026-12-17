using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Koha.Generated.Items;
using Minioasis.Koha.Generated.Items.Contracts;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// Reads the source of an item (<c>getItem</c>), and changes the barcode, the shelf mark, the source, and the price of
/// an item (<c>updateBiblioItem</c>), and translates Koha's answers (brief 014, rules 5 and 8; brief 026, rule 5;
/// brief 031, rule 1; ER-010). The change is sent one time and is never repeated (EX-010).
/// </summary>
/// <remarks>
/// The change is built here and not by the generated client. The generated client writes its body with the
/// serializer settings of add copy, which leave out every property that is <c>null</c>; rule 5 needs an empty shelf
/// mark sent as <c>"callnumber": null</c>, so that Koha clears it, and brief 026, rule 5, needs a copy without a source
/// sent as <c>"acquisition_source": null</c> for the same reason (test Koha, 26.11, 2026-12-11), and brief 031, rule 1,
/// needs a copy without a price sent as <c>"replacement_price": null</c> (test Koha, 26.11, 2026-12-13). The path, method, and
/// fields come from <c>updateBiblioItem</c> in <c>contracts/biblios.openapi.json</c> (EX-001).
/// </remarks>
internal sealed class KohaUpdateCopyAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaUpdateCopyAdapter> logger) : IUpdateCopyGateway
{
    public async Task<CopySource?> ReadCopySourceAsync(
        TitleId titleId,
        ItemId copyId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(titleId);
        ArgumentNullException.ThrowIfNull(copyId);

        var client = new GeneratedKohaItemClient(httpClientFactory.CreateClient(KohaClientNames.Api))
        {
            BaseUrl = options.Value.ApiBaseAddress.AbsoluteUri,
        };

        try
        {
            var item = await client.GetItemAsync(copyId.Value, cancellationToken);
            if (item.Item_id != copyId.Value)
            {
                throw KohaFailures.InvalidAnswer(logger, Operation("getItem", titleId, copyId), 200);
            }

            return item.Biblio_id == titleId.Value ? new CopySource(KohaCopySource.Read(item.Acquisition_source)) : null;
        }
        catch (KohaServiceException<Error> exception) when (exception is { StatusCode: 404, Result.Error_code: "not_found" })
        {
            // Brief 001, part 3: a 404 is "not found" only when its body has error_code not_found.
            return null;
        }
        catch (KohaServiceException exception)
        {
            throw KohaFailures.Status(logger, Operation("getItem", titleId, copyId), exception.StatusCode);
        }
    }

    public async Task<UpdateCopyOutcome> UpdateCopyAsync(
        TitleId titleId,
        ItemId copyId,
        NewCopy copy,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(titleId);
        ArgumentNullException.ThrowIfNull(copyId);
        ArgumentNullException.ThrowIfNull(copy);

        var body = new JsonObject
        {
            ["external_id"] = copy.Barcode,
            ["callnumber"] = copy.ShelfMark,
            ["acquisition_source"] = copy.SourceId,
            ["replacement_price"] = copy.Price,
        };
        var path = string.Create(CultureInfo.InvariantCulture, $"biblios/{titleId.Value}/items/{copyId.Value}");
        using var content = new StringContent(body.ToJsonString(), new MediaTypeHeaderValue("application/json"));
        using var request = new HttpRequestMessage(HttpMethod.Put, new Uri(options.Value.ApiBaseAddress, path))
        {
            Content = content,
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        // Rule 5: Koha's 404 means that the title has no such item, because Koha checks that the item belongs to the
        // title.
        return status switch
        {
            200 => UpdateCopyOutcome.Updated,
            409 => UpdateCopyOutcome.BarcodeInUse,
            404 => UpdateCopyOutcome.CopyNotFound,
            _ => throw KohaFailures.Status(logger, Operation("updateBiblioItem", titleId, copyId), status),
        };
    }

    private static string Operation(string kohaOperation, TitleId titleId, ItemId copyId) =>
        $"{kohaOperation} in titles.update_copy for title {titleId}, copy {copyId}";
}
