using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Results;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Generated.Items;
using Minioasis.Koha.Generated.Items.Contracts;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// Reads the source of an item (<c>getItem</c>), and changes the barcode, the shelf mark, the source, and the price of
/// an item (<c>updateBiblioItem</c>), and translates Koha's answers into outcomes (brief 014, rules 5 and 8; brief 026,
/// rule 5; brief 031, rule 1; ER-010). The change is sent one time and is never repeated (EX-010).
/// </summary>
/// <remarks>
/// The change is built here and not by the generated client. The generated client writes its body with the
/// serializer settings of add copy, which leave out every property that is <c>null</c>; rule 5 needs an empty shelf
/// mark sent as <c>"callnumber": null</c>, so that Koha clears it, and brief 026, rule 5, needs a copy without a source
/// sent as <c>"acquisition_source": null</c> for the same reason (test Koha, 26.11, 2026-12-11), and brief 031, rule 1,
/// needs a copy without a price sent as <c>"replacement_price": null</c> (test Koha, 26.11, 2026-12-13). The path, method, and
/// fields come from <c>updateBiblioItem</c> in <c>contracts/biblios.openapi.json</c> (EX-001).
/// </remarks>
internal sealed partial class KohaUpdateCopyAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaUpdateCopyAdapter> logger) : IUpdateCopyGateway
{
    public async Task<CopySourceGatewayResult> ReadCopySourceAsync(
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
                return ReadFailed(ReadCopyOutcome.InvalidResponse, titleId, copyId, statusCode: 200);
            }

            return item.Biblio_id == titleId.Value
                ? CopySourceGatewayResult.Found(KohaCopySource.Read(item.Acquisition_source))
                : CopySourceGatewayResult.Failed(ReadCopyOutcome.CopyNotFound);
        }
        catch (KohaServiceException exception)
        {
            return ReadFailed(TranslateRead(exception), titleId, copyId, exception.StatusCode);
        }
        catch (KohaAuthenticationException)
        {
            return ReadFailed(ReadCopyOutcome.AuthenticationFailed, titleId, copyId, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return ReadFailed(ReadCopyOutcome.Unavailable, titleId, copyId, statusCode: null);
        }
        catch (TimeoutException)
        {
            return ReadFailed(ReadCopyOutcome.Unavailable, titleId, copyId, statusCode: null);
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

        try
        {
            using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            return status == 200 ? UpdateCopyOutcome.Updated : Failed(Translate(status), titleId, copyId, status);
        }
        catch (KohaAuthenticationException)
        {
            return Failed(UpdateCopyOutcome.AuthenticationFailed, titleId, copyId, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return Failed(UpdateCopyOutcome.Unavailable, titleId, copyId, statusCode: null);
        }
        catch (TimeoutException)
        {
            return Failed(UpdateCopyOutcome.Unavailable, titleId, copyId, statusCode: null);
        }
    }

    /// <summary>
    /// The translation of brief 001, part 3, for the read: a 404 is "not found" only when its body has
    /// <c>error_code</c> <c>not_found</c>. A 401 arrives here only after the one retry.
    /// </summary>
    private static ReadCopyOutcome TranslateRead(KohaServiceException exception) => exception.StatusCode switch
    {
        401 or 403 => ReadCopyOutcome.AuthenticationFailed,
        429 or (>= 500 and <= 599) => ReadCopyOutcome.Unavailable,
        404 when exception is KohaServiceException<Error> { Result.Error_code: "not_found" } => ReadCopyOutcome.CopyNotFound,
        _ => ReadCopyOutcome.InvalidResponse,
    };

    /// <summary>
    /// Rule 5 and the translation of brief 013, rule 10: Koha's 404 means that the title has no such item, because
    /// Koha checks that the item belongs to the title.
    /// </summary>
    private static UpdateCopyOutcome Translate(int status) => status switch
    {
        409 => UpdateCopyOutcome.BarcodeInUse,
        404 => UpdateCopyOutcome.CopyNotFound,
        401 or 403 => UpdateCopyOutcome.AuthenticationFailed,
        429 or (>= 500 and <= 599) => UpdateCopyOutcome.Unavailable,
        _ => UpdateCopyOutcome.InvalidResponse,
    };

    private CopySourceGatewayResult ReadFailed(ReadCopyOutcome outcome, TitleId titleId, ItemId copyId, int? statusCode)
    {
        if (outcome != ReadCopyOutcome.CopyNotFound)
        {
            LogReadFailure(titleId.Value, copyId.Value, outcome, statusCode);
        }

        return CopySourceGatewayResult.Failed(outcome);
    }

    private UpdateCopyOutcome Failed(UpdateCopyOutcome outcome, TitleId titleId, ItemId copyId, int? statusCode)
    {
        if (outcome is not (UpdateCopyOutcome.BarcodeInUse or UpdateCopyOutcome.CopyNotFound))
        {
            LogFailure(titleId.Value, copyId.Value, outcome, statusCode);
        }

        return outcome;
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha getItem failed in titles.update_copy for title {TitleId}, copy {CopyId}: {Outcome}, Koha status {KohaStatus}.")]
    private partial void LogReadFailure(int titleId, int copyId, ReadCopyOutcome outcome, int? kohaStatus);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha updateBiblioItem failed in titles.update_copy for title {TitleId}, copy {CopyId}: {Outcome}, Koha status {KohaStatus}.")]
    private partial void LogFailure(int titleId, int copyId, UpdateCopyOutcome outcome, int? kohaStatus);
}
