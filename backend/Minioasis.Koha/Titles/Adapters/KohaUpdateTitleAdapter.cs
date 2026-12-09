using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Results;
using Minioasis.Koha.Authentication.Exceptions;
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
/// (<c>updateBiblioItem</c>). Koha's answers are translated into outcomes (brief 014, rule 8; ER-010), and each write is
/// sent one time and never again (EX-010).
/// </summary>
/// <remarks>
/// The two MARC-in-JSON requests are built here and not by a generated client, because Koha's contract gives
/// <c>getBiblio</c> no response schema and <c>updateBiblio</c> no request body. They go through the same
/// <see cref="HttpClient"/> and handlers as the generated clients, to the paths of those operations in
/// <c>contracts/official_koha_openapi.json</c> (brief 013, part 3; EX-001).
/// </remarks>
internal sealed partial class KohaUpdateTitleAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaUpdateTitleAdapter> logger) : IUpdateTitleGateway
{
    /// <summary>Koha's page size that returns every entry; Koha otherwise returns 20 (brief 013, part 3).</summary>
    private const int EveryEntry = -1;

    public async Task<TitleRecordGatewayResult> ReadTitleRecordAsync(TitleId titleId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(titleId);

        using var request = new HttpRequestMessage(HttpMethod.Get, BiblioUri(titleId));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(KohaMarcTitleRecord.MediaType));

        try
        {
            using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
            if (status == 404 && HasNotFoundCode(answer))
            {
                return TitleRecordGatewayResult.Failed(GetTitleOutcome.NotFound);
            }

            if (status != 200)
            {
                return ReadFailed(KohaStatusFailureMapper.ToFailure(status), titleId, status);
            }

            return answer is not null && KohaMarcTitleRecord.Read(answer.RootElement) is { } fields
                ? TitleRecordGatewayResult.Found(new TitleRecord(fields, answer.RootElement.GetRawText()))
                : ReadFailed(KohaFailure.InvalidResponse, titleId, status);
        }
        catch (KohaAuthenticationException)
        {
            return ReadFailed(KohaFailure.AuthenticationFailed, titleId, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return ReadFailed(KohaFailure.Unavailable, titleId, statusCode: null);
        }
        catch (TimeoutException)
        {
            return ReadFailed(KohaFailure.Unavailable, titleId, statusCode: null);
        }
    }

    public async Task<UpdateTitleOutcome> UpdateTitleAsync(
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

        try
        {
            using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            return status == 200
                ? UpdateTitleOutcome.Updated
                : WriteFailed("updateBiblio", KohaStatusFailureMapper.ToFailure(status), titleId, status);
        }
        catch (KohaAuthenticationException)
        {
            return WriteFailed("updateBiblio", KohaFailure.AuthenticationFailed, titleId, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return WriteFailed("updateBiblio", KohaFailure.Unavailable, titleId, statusCode: null);
        }
        catch (TimeoutException)
        {
            return WriteFailed("updateBiblio", KohaFailure.Unavailable, titleId, statusCode: null);
        }
    }

    public async Task<ListGatewayResult<CopyMaterialType>> ListCopyMaterialTypesAsync(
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
                    return ListFailed(KohaFailure.InvalidResponse, titleId, statusCode: 200);
                }

                copies.Add(new CopyMaterialType(item.Item_id, item.Item_type_id));
            }

            return ListGatewayResult<CopyMaterialType>.Listed(copies);
        }
        catch (KohaServiceException exception)
        {
            return ListFailed(KohaStatusFailureMapper.ToFailure(exception.StatusCode), titleId, exception.StatusCode);
        }
        catch (KohaAuthenticationException)
        {
            return ListFailed(KohaFailure.AuthenticationFailed, titleId, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return ListFailed(KohaFailure.Unavailable, titleId, statusCode: null);
        }
        catch (TimeoutException)
        {
            return ListFailed(KohaFailure.Unavailable, titleId, statusCode: null);
        }
    }

    /// <summary>
    /// Sends <c>{"item_type_id": …}</c> and nothing else: the serializer settings of the generated client leave out
    /// every property that is not set (<see cref="KohaCopySerializerSettings"/>), and Koha keeps every value that the
    /// request does not name (brief 014, part 4).
    /// </summary>
    public async Task<UpdateTitleOutcome> SetCopyMaterialTypeAsync(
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
            return UpdateTitleOutcome.Updated;
        }
        catch (KohaServiceException exception)
        {
            return WriteFailed("updateBiblioItem", KohaStatusFailureMapper.ToFailure(exception.StatusCode), titleId, exception.StatusCode);
        }
        catch (KohaAuthenticationException)
        {
            return WriteFailed("updateBiblioItem", KohaFailure.AuthenticationFailed, titleId, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return WriteFailed("updateBiblioItem", KohaFailure.Unavailable, titleId, statusCode: null);
        }
        catch (TimeoutException)
        {
            return WriteFailed("updateBiblioItem", KohaFailure.Unavailable, titleId, statusCode: null);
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

    private TitleRecordGatewayResult ReadFailed(KohaFailure failure, TitleId titleId, int? statusCode)
    {
        LogFailure("getBiblio", titleId.Value, failure, statusCode);
        return TitleRecordGatewayResult.Failed(failure switch
        {
            KohaFailure.AuthenticationFailed => GetTitleOutcome.AuthenticationFailed,
            KohaFailure.Unavailable => GetTitleOutcome.Unavailable,
            _ => GetTitleOutcome.InvalidResponse,
        });
    }

    private ListGatewayResult<CopyMaterialType> ListFailed(KohaFailure failure, TitleId titleId, int? statusCode)
    {
        LogFailure("getBiblioItems", titleId.Value, failure, statusCode);
        return ListGatewayResult<CopyMaterialType>.Failed(KohaFailureListOutcomeMapper.ToListOutcome(failure));
    }

    private UpdateTitleOutcome WriteFailed(string kohaOperation, KohaFailure failure, TitleId titleId, int? statusCode)
    {
        LogFailure(kohaOperation, titleId.Value, failure, statusCode);
        return failure switch
        {
            KohaFailure.AuthenticationFailed => UpdateTitleOutcome.AuthenticationFailed,
            KohaFailure.Unavailable => UpdateTitleOutcome.Unavailable,
            _ => UpdateTitleOutcome.InvalidResponse,
        };
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha {KohaOperation} failed in titles.update for title {TitleId}: {Failure}, Koha status {KohaStatus}.")]
    private partial void LogFailure(string kohaOperation, int titleId, KohaFailure failure, int? kohaStatus);
}
