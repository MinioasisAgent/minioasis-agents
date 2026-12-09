using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Results;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// Creates a title in Koha (<c>addBiblio</c>) with the record of brief 013, rule 7, and translates Koha's answer into
/// an outcome (rule 10; ER-010). The request is sent one time and is never repeated (rule 9; EX-010).
/// </summary>
/// <remarks>
/// The request is built here and not by a generated client, because Koha's contract gives <c>addBiblio</c> no request
/// body. It goes through the same <see cref="HttpClient"/> and handlers as the generated clients, to the path of
/// <c>addBiblio</c> in <c>contracts/official_koha_openapi.json</c> (brief 013, part 3; EX-001).
/// </remarks>
internal sealed partial class KohaAddTitleAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaAddTitleAdapter> logger) : IAddTitleGateway
{
    /// <summary>The path of <c>addBiblio</c>.</summary>
    private const string AddBiblioPath = "biblios";

    /// <summary>
    /// Koha saves a title even when it looks like one it holds (brief 013, part 4), so that every Koha behaves alike
    /// whatever its search index and matching rules.
    /// </summary>
    private const string ConfirmNotDuplicateHeader = "x-confirm-not-duplicate";

    public async Task<AddTitleGatewayResult> AddTitleAsync(NewTitle title, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(title);

        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        using var content = new ByteArrayContent(KohaMarcTitleRecord.Write(title));
        content.Headers.ContentType = new MediaTypeHeaderValue(KohaMarcTitleRecord.MediaType);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(options.Value.ApiBaseAddress, AddBiblioPath))
        {
            Content = content,
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add(ConfirmNotDuplicateHeader, "1");

        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            if (status != 200)
            {
                return Failed(KohaStatusFailureMapper.ToFailure(status), status);
            }

            using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
            return ReadTitleId(answer) is { } titleId
                ? AddTitleGatewayResult.Added(titleId)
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

    /// <summary>The new title's number: Koha answers <c>{"id": 42}</c>, and only a positive whole number counts.</summary>
    private static TitleId? ReadTitleId(JsonDocument? answer) =>
        answer?.RootElement is { ValueKind: JsonValueKind.Object } root
        && ReadableJson.Properties(root).TryGetValue("id", out var id)
        && id.ValueKind == JsonValueKind.Number
        && id.TryGetInt32(out var number)
        && TitleId.TryCreate(number, out var titleId)
            ? titleId
            : null;

    private AddTitleGatewayResult Failed(KohaFailure failure, int? statusCode)
    {
        LogFailure(KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode);
        return AddTitleGatewayResult.Failed(failure switch
        {
            KohaFailure.AuthenticationFailed => AddTitleOutcome.AuthenticationFailed,
            KohaFailure.Unavailable => AddTitleOutcome.Unavailable,
            _ => AddTitleOutcome.InvalidResponse,
        });
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha addBiblio failed in titles.add: {ErrorCode}, Koha status {KohaStatus}.")]
    private partial void LogFailure(string errorCode, int? kohaStatus);
}
