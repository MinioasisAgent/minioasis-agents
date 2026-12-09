using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// Reads the titles with the highest numbers from Koha with one <c>listBiblio</c> request, and translates Koha's answer
/// into an outcome (brief 013, part 3; ER-010).
/// </summary>
/// <remarks>
/// The request is built here and not by a generated client, because Koha's contract gives the answer 200 of
/// <c>listBiblio</c> no schema, so a generated method would return nothing. It goes through the same
/// <see cref="HttpClient"/> and handlers as the generated clients, to the path and with the parameters of
/// <c>listBiblio</c> in <c>contracts/official_koha_openapi.json</c> (EX-001). Koha answers 406 without
/// <c>Accept: application/json</c> (test Koha, 26.11, 2026-12-09).
/// </remarks>
internal sealed partial class KohaListRecentTitlesAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaListRecentTitlesAdapter> logger) : IListRecentTitlesGateway
{
    public async Task<ListGatewayResult<RecentTitle>> ListRecentTitlesAsync(int count, CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(
                options.Value.ApiBaseAddress,
                string.Create(CultureInfo.InvariantCulture, $"biblios?_order_by=-biblio_id&_per_page={count}")));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            if (status != 200)
            {
                return Failed(KohaStatusFailureMapper.ToFailure(status), status);
            }

            using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
            return ReadTitles(answer) is { } titles
                ? ListGatewayResult<RecentTitle>.Listed(titles)
                : Failed(KohaFailure.InvalidResponse, status);
        }
        catch (KohaAuthenticationException)
        {
            return Failed(KohaFailure.AuthenticationFailed, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return Failed(KohaFailure.Unavailable, statusCode: null);
        }
        catch (TimeoutException)
        {
            return Failed(KohaFailure.Unavailable, statusCode: null);
        }
    }

    /// <summary>
    /// A JSON array of objects, each with a positive <c>biblio_id</c>, and with <c>title</c>, <c>author</c>, and
    /// <c>isbn</c> each a string, <c>null</c>, or missing. Any other answer is an invalid response.
    /// </summary>
    private static List<RecentTitle>? ReadTitles(JsonDocument? answer)
    {
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } biblios)
        {
            return null;
        }

        var titles = new List<RecentTitle>();
        foreach (var biblio in biblios.EnumerateArray())
        {
            if (biblio.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var properties = ReadableJson.Properties(biblio);
            if (!properties.TryGetValue("biblio_id", out var biblioId)
                || biblioId.ValueKind != JsonValueKind.Number
                || !biblioId.TryGetInt32(out var number)
                || !TitleId.TryCreate(number, out var titleId)
                || !TryOptionalText(properties, "title", out var title)
                || !TryOptionalText(properties, "author", out var author)
                || !TryOptionalText(properties, "isbn", out var isbn))
            {
                return null;
            }

            titles.Add(new RecentTitle(titleId, title, author, isbn));
        }

        return titles;
    }

    /// <summary>A string, <c>null</c>, or a missing property. A string that cannot be read as text is not valid.</summary>
    private static bool TryOptionalText(IReadOnlyDictionary<string, JsonElement> properties, string name, out string? value)
    {
        value = null;
        if (!properties.TryGetValue(name, out var element) || element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        value = ReadableJson.Text(element);
        return value is not null;
    }

    private ListGatewayResult<RecentTitle> Failed(KohaFailure failure, int? statusCode)
    {
        LogFailure(KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode);
        return ListGatewayResult<RecentTitle>.Failed(KohaFailureListOutcomeMapper.ToListOutcome(failure));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha listBiblio failed in titles.list_recent: {ErrorCode}, Koha status {KohaStatus}.")]
    private partial void LogFailure(string errorCode, int? kohaStatus);
}
