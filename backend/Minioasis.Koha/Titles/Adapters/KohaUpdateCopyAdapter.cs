using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// Changes the barcode and the shelf mark of an item (<c>updateBiblioItem</c>) and translates Koha's answer into an
/// outcome (brief 014, rules 5 and 8; ER-010). The request is sent one time and is never repeated (EX-010).
/// </summary>
/// <remarks>
/// The request is built here and not by the generated client. The generated client writes its body with the
/// serializer settings of add copy, which leave out every property that is <c>null</c>; rule 5 needs an empty shelf
/// mark sent as <c>"callnumber": null</c>, so that Koha clears it. The path, method, and fields come from
/// <c>updateBiblioItem</c> in <c>contracts/biblios.openapi.json</c> (EX-001).
/// </remarks>
internal sealed partial class KohaUpdateCopyAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaUpdateCopyAdapter> logger) : IUpdateCopyGateway
{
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
        Message = "Koha updateBiblioItem failed in titles.update_copy for title {TitleId}, copy {CopyId}: {Outcome}, Koha status {KohaStatus}.")]
    private partial void LogFailure(int titleId, int copyId, UpdateCopyOutcome outcome, int? kohaStatus);
}
