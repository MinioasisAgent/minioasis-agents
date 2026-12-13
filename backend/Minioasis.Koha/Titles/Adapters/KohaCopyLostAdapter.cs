using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Results;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Loans.Adapters;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// Reads a copy's status among the title's items (<c>getBiblioItems</c>), and sets the item's <c>lost_status</c>
/// (<c>updateBiblioItem</c>), and translates Koha's answers into outcomes (brief 031, part 3, rules 2 to 4; ER-010).
/// The write is sent one time and is never repeated (EX-010).
/// </summary>
/// <remarks>
/// The requests are built here and not by a generated client, because the generated <c>getBiblioItems</c> cannot send
/// <c>x-koha-embed</c>, and because the generated <c>updateBiblioItem</c> would send every property of its item type.
/// The paths, methods, and fields come from <c>getBiblioItems</c> and <c>updateBiblioItem</c> in
/// <c>contracts/biblios.openapi.json</c> (EX-001). Koha's <c>lost_status</c> 1 makes the status <c>["lost"]</c> and sets
/// <c>lost_date</c>, and 0 clears both; a write with only <c>lost_status</c> keeps every other value of the item
/// (test Koha, 26.11, 2026-12-13; brief 031, decision 2).
/// </remarks>
internal sealed partial class KohaCopyLostAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaCopyLostAdapter> logger) : ICopyLostGateway
{
    private const string Json = "application/json";

    public async Task<CopyStatusGatewayResult> ReadCopyStatusAsync(
        TitleId titleId,
        ItemId copyId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(titleId);
        ArgumentNullException.ThrowIfNull(copyId);

        var path = string.Create(CultureInfo.InvariantCulture, $"biblios/{titleId.Value}/items?_per_page=-1");
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(options.Value.ApiBaseAddress, path));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(Json));
        request.Headers.Add(KohaLoanJson.EmbedHeader, "_status");

        try
        {
            using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
            if (status == 200)
            {
                return ReadStatus(answer, copyId, out var copyStatus)
                    ? copyStatus is null
                        ? CopyStatusGatewayResult.Failed(ReadCopyOutcome.CopyNotFound)
                        : CopyStatusGatewayResult.Found(copyStatus)
                    : ReadFailed(ReadCopyOutcome.InvalidResponse, titleId, copyId, status);
            }

            return status == 404 && KohaLoanJson.IsNotFound(answer)
                ? CopyStatusGatewayResult.Failed(ReadCopyOutcome.CopyNotFound)
                : ReadFailed(TranslateRead(status), titleId, copyId, status);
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

    public async Task<SetCopyLostOutcome> SetCopyLostAsync(
        TitleId titleId,
        ItemId copyId,
        bool lost,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(titleId);
        ArgumentNullException.ThrowIfNull(copyId);

        var body = new JsonObject { ["lost_status"] = lost ? 1 : 0 };
        var path = string.Create(CultureInfo.InvariantCulture, $"biblios/{titleId.Value}/items/{copyId.Value}");
        using var content = new StringContent(body.ToJsonString(), new MediaTypeHeaderValue(Json));
        using var request = new HttpRequestMessage(HttpMethod.Put, new Uri(options.Value.ApiBaseAddress, path))
        {
            Content = content,
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(Json));

        try
        {
            using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            return status == 200 ? SetCopyLostOutcome.Changed : Failed(Translate(status), titleId, copyId, status);
        }
        catch (KohaAuthenticationException)
        {
            return Failed(SetCopyLostOutcome.AuthenticationFailed, titleId, copyId, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return Failed(SetCopyLostOutcome.Unavailable, titleId, copyId, statusCode: null);
        }
        catch (TimeoutException)
        {
            return Failed(SetCopyLostOutcome.Unavailable, titleId, copyId, statusCode: null);
        }
    }

    /// <summary>
    /// Reads a JSON array of items, each an object with a positive <c>item_id</c>. The copy's status is the
    /// <c>_status</c> of the item with the copy's number, read as <see cref="KohaTitleJson.ReadStatus"/> reads it, or
    /// <c>null</c> when the title has no such item. Returns false when the answer cannot be read.
    /// </summary>
    private static bool ReadStatus(JsonDocument? answer, ItemId copyId, out List<string>? copyStatus)
    {
        copyStatus = null;
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } items)
        {
            return false;
        }

        foreach (var item in items.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            var properties = ReadableJson.Properties(item);
            if (!properties.TryGetValue("item_id", out var itemId)
                || itemId.ValueKind != JsonValueKind.Number
                || !itemId.TryGetInt32(out var id)
                || id <= 0)
            {
                return false;
            }

            if (id == copyId.Value)
            {
                copyStatus = KohaTitleJson.ReadStatus(properties);
                return copyStatus is not null;
            }
        }

        return true;
    }

    /// <summary>
    /// The translation of brief 001, part 3, for the read: a 404 is "not found" only when its body has
    /// <c>error_code</c> <c>not_found</c>, which the caller has checked. A 401 arrives here only after the one retry.
    /// </summary>
    private static ReadCopyOutcome TranslateRead(int status) => status switch
    {
        401 or 403 => ReadCopyOutcome.AuthenticationFailed,
        429 or (>= 500 and <= 599) => ReadCopyOutcome.Unavailable,
        _ => ReadCopyOutcome.InvalidResponse,
    };

    /// <summary>
    /// Rule 4 and the translation of brief 001, part 3: Koha's 404 on the write means that the title has no such item,
    /// because Koha checks that the item belongs to the title.
    /// </summary>
    private static SetCopyLostOutcome Translate(int status) => status switch
    {
        404 => SetCopyLostOutcome.CopyNotFound,
        401 or 403 => SetCopyLostOutcome.AuthenticationFailed,
        429 or (>= 500 and <= 599) => SetCopyLostOutcome.Unavailable,
        _ => SetCopyLostOutcome.InvalidResponse,
    };

    private CopyStatusGatewayResult ReadFailed(ReadCopyOutcome outcome, TitleId titleId, ItemId copyId, int? statusCode)
    {
        LogReadFailure(titleId.Value, copyId.Value, outcome, statusCode);
        return CopyStatusGatewayResult.Failed(outcome);
    }

    private SetCopyLostOutcome Failed(SetCopyLostOutcome outcome, TitleId titleId, ItemId copyId, int? statusCode)
    {
        if (outcome != SetCopyLostOutcome.CopyNotFound)
        {
            LogFailure(titleId.Value, copyId.Value, outcome, statusCode);
        }

        return outcome;
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha getBiblioItems failed in titles.mark_copy_lost or titles.mark_copy_found for title {TitleId}, copy {CopyId}: {Outcome}, Koha status {KohaStatus}.")]
    private partial void LogReadFailure(int titleId, int copyId, ReadCopyOutcome outcome, int? kohaStatus);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha updateBiblioItem failed in titles.mark_copy_lost or titles.mark_copy_found for title {TitleId}, copy {CopyId}: {Outcome}, Koha status {KohaStatus}.")]
    private partial void LogFailure(int titleId, int copyId, SetCopyLostOutcome outcome, int? kohaStatus);
}
