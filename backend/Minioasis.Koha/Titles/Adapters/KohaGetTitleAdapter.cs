using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Results;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Generated.Biblios;
using Minioasis.Koha.Generated.Biblios.Contracts;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// Reads one title from Koha as MARC-in-JSON (<c>getBiblio</c>), then its items (<c>getBiblioItems</c>), and
/// translates Koha's answers into an outcome (brief 013, rules 8 and 10; ER-010).
/// </summary>
/// <remarks>
/// The request for the record is built here and not by a generated client, because Koha's contract gives
/// <c>getBiblio</c> no response schema. It goes through the same <see cref="HttpClient"/> and handlers as the
/// generated clients, to the path of <c>getBiblio</c> in <c>contracts/official_koha_openapi.json</c> (brief 013,
/// part 3; EX-001).
/// </remarks>
internal sealed partial class KohaGetTitleAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaGetTitleAdapter> logger) : IGetTitleGateway
{
    /// <summary>Koha's page size that returns every entry; Koha otherwise returns 20 (brief 013, part 3).</summary>
    private const int EveryEntry = -1;

    public async Task<GetTitleGatewayResult> GetTitleAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(titleId);

        try
        {
            var (outcome, title, status) = await GetRecordAsync(titleId, cancellationToken);
            if (title is null)
            {
                return Failed(outcome, status);
            }

            var copies = await GetCopiesAsync(titleId, cancellationToken);
            return copies is null
                ? Failed(GetTitleOutcome.InvalidResponse, statusCode: 200)
                : GetTitleGatewayResult.Found(title, copies);
        }
        catch (KohaServiceException exception)
        {
            return Failed(Translate(exception.StatusCode, IsNotFound(exception)), exception.StatusCode);
        }
        catch (KohaAuthenticationException)
        {
            return Failed(GetTitleOutcome.AuthenticationFailed, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return Failed(GetTitleOutcome.Unavailable, statusCode: null);
        }
        catch (TimeoutException)
        {
            return Failed(GetTitleOutcome.Unavailable, statusCode: null);
        }
    }

    /// <summary>
    /// The translation of brief 001, part 3, which rule 10 applies to the reads: a 404 is "not found" only when its
    /// body has <c>error_code</c> <c>not_found</c>. A 401 arrives here only after the one retry.
    /// </summary>
    private static GetTitleOutcome Translate(int status, bool notFound) => status switch
    {
        401 or 403 => GetTitleOutcome.AuthenticationFailed,
        429 or (>= 500 and <= 599) => GetTitleOutcome.Unavailable,
        404 when notFound => GetTitleOutcome.NotFound,
        _ => GetTitleOutcome.InvalidResponse,
    };

    private async Task<(GetTitleOutcome Outcome, StoredTitle? Title, int Status)> GetRecordAsync(
        TitleId titleId,
        CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(options.Value.ApiBaseAddress, "biblios/" + titleId.Value.ToString(CultureInfo.InvariantCulture)));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(KohaMarcTitleRecord.MediaType));

        using var response = await client.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        if (status != 200)
        {
            return (Translate(status, HasNotFoundCode(answer)), null, status);
        }

        return answer is not null && KohaMarcTitleRecord.Read(answer.RootElement) is { } title
            ? (GetTitleOutcome.Found, title, status)
            : (GetTitleOutcome.InvalidResponse, null, status);
    }

    /// <summary>Every item of the title, or null when one of them has no positive number.</summary>
    private async Task<List<StoredCopy>?> GetCopiesAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        var client = new GeneratedKohaBiblioClient(httpClientFactory.CreateClient(KohaClientNames.Api))
        {
            BaseUrl = options.Value.ApiBaseAddress.AbsoluteUri,
        };

        var items = await client.GetBiblioItemsAsync(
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

        var copies = new List<StoredCopy>();
        foreach (var item in items)
        {
            if (item is null || item.Item_id <= 0)
            {
                return null;
            }

            copies.Add(new StoredCopy(
                item.Item_id,
                item.External_id,
                item.Callnumber,
                KohaCopySource.Read(item.Acquisition_source)));
        }

        return copies;
    }

    private static bool HasNotFoundCode(JsonDocument? answer) =>
        answer?.RootElement is { ValueKind: JsonValueKind.Object } root
        && ReadableJson.Text(ReadableJson.Properties(root), "error_code") == "not_found";

    private static bool IsNotFound(KohaServiceException exception) =>
        exception is KohaServiceException<Error> { Result.Error_code: "not_found" };

    private GetTitleGatewayResult Failed(GetTitleOutcome outcome, int? statusCode)
    {
        if (outcome != GetTitleOutcome.NotFound)
        {
            LogFailure(outcome, statusCode);
        }

        return GetTitleGatewayResult.Failed(outcome);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha getBiblio or getBiblioItems failed in titles.get: {Outcome}, Koha status {KohaStatus}.")]
    private partial void LogFailure(GetTitleOutcome outcome, int? kohaStatus);
}
