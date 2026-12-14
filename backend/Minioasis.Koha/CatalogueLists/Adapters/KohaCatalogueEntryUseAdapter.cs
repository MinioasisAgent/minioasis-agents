using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Outcomes;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.CatalogueLists.Adapters;

/// <summary>
/// Reads whether a title or a copy holds the number of an entry of a catalogue list, with one read of at most one
/// record, and translates Koha's answer into an outcome (brief 033, part 3, rule 3; ER-010).
/// </summary>
/// <remarks>
/// A title holds a publisher's number in <c>publisher</c> and a series' number in <c>series_title</c>, and its tags'
/// numbers, joined with <c>" | "</c>, in <c>collection_title</c>; a copy holds a source's number in
/// <c>acquisition_source</c> (brief 032, part 3, and decision 4). The title is read with <c>listBiblio</c> and the copy
/// with <c>listItems</c>, each with the query <c>q</c> and <c>_per_page=1</c>, to the paths and with the parameters of
/// <c>contracts/official_koha_openapi.json</c> and <c>contracts/items.openapi.json</c> (EX-001). The requests are built
/// here because Koha's contract gives the answer 200 of <c>listBiblio</c> no schema, and so that both reads share one
/// translation. Koha answers 406 to <c>listBiblio</c> without <c>Accept: application/json</c> (test Koha, 26.11,
/// 2026-12-09). Koha found the title or the copy that held the number in each of the four places, and none once the
/// title or the copy no longer held it (test Koha, 26.11, 2026-12-13, with <c>690 $a</c> mapped to
/// <c>biblioitems.collectiontitle</c>). Logs hold the entry's number, which brief 033, part 3, allows.
/// </remarks>
internal sealed partial class KohaCatalogueEntryUseAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaCatalogueEntryUseAdapter> logger) : IFindCatalogueEntryUseGateway
{
    public async Task<CatalogueEntryUseOutcome> FindCatalogueEntryUseAsync(
        CatalogueList list,
        CatalogueEntryId entryId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entryId);

        var (path, query) = Query(list, entryId);
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(options.Value.ApiBaseAddress, $"{path}?q={Uri.EscapeDataString(query.ToJsonString())}&_per_page=1"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        try
        {
            using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            if (status != 200)
            {
                return Failed(KohaStatusFailureMapper.ToFailure(status), list, entryId, status);
            }

            using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
            return answer?.RootElement is { ValueKind: JsonValueKind.Array } records
                ? records.GetArrayLength() == 0 ? CatalogueEntryUseOutcome.Unused : CatalogueEntryUseOutcome.Used
                : Failed(KohaFailure.InvalidResponse, list, entryId, status);
        }
        catch (KohaAuthenticationException)
        {
            return Failed(KohaFailure.AuthenticationFailed, list, entryId, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return Failed(KohaFailure.Unavailable, list, entryId, statusCode: null);
        }
        catch (TimeoutException)
        {
            return Failed(KohaFailure.Unavailable, list, entryId, statusCode: null);
        }
    }

    /// <summary>
    /// The path to read and the condition of brief 033, part 3: the place holds the entry's number, written in decimal.
    /// </summary>
    private static (string Path, JsonObject Query) Query(CatalogueList list, CatalogueEntryId entryId)
    {
        var number = entryId.Value.ToString(CultureInfo.InvariantCulture);
        return list switch
        {
            CatalogueList.Publishers => ("biblios", new JsonObject { ["publisher"] = number }),
            CatalogueList.Series => ("biblios", new JsonObject { ["series_title"] = number }),
            CatalogueList.Tags => ("biblios", new JsonObject { ["collection_title"] = KohaQuery.HoldsTag([entryId.Value]) }),
            CatalogueList.Sources => ("items", new JsonObject { ["acquisition_source"] = number }),
            _ => throw new ArgumentOutOfRangeException(nameof(list), list, "An unknown catalogue list."),
        };
    }

    private CatalogueEntryUseOutcome Failed(KohaFailure failure, CatalogueList list, CatalogueEntryId entryId, int? statusCode)
    {
        LogFailure(list, entryId.Value, failure, statusCode);
        return failure switch
        {
            KohaFailure.AuthenticationFailed => CatalogueEntryUseOutcome.AuthenticationFailed,
            KohaFailure.Unavailable => CatalogueEntryUseOutcome.Unavailable,
            KohaFailure.InvalidResponse => CatalogueEntryUseOutcome.InvalidResponse,
            _ => throw new ArgumentOutOfRangeException(nameof(failure), failure, "An unknown failure."),
        };
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha failed the use check of entry {VendorId} of the catalogue list {List}: {Failure}, Koha status {KohaStatus}.")]
    private partial void LogFailure(CatalogueList list, int vendorId, KohaFailure failure, int? kohaStatus);
}
