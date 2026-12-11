using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Results;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Minioasis.Koha.Loans.Adapters;

/// <summary>
/// Reads the effective rule <c>renewalsallowed</c> of a patron category from Koha with one <c>listCirculationRules</c>
/// request, and translates Koha's answer into an outcome (brief 021, rule 10; ER-010).
/// </summary>
/// <remarks>
/// The request is built here and not by the generated client, because the generated entries cannot be read by the
/// test of brief 004, part 3. The path and the parameters come from <c>listCirculationRules</c> in
/// <c>contracts/circulation_rules.openapi.json</c> (EX-001). Without <c>effective=false</c>, Koha answers in effective
/// mode: one entry whose context is <c>*</c>, with the value that Koha applies to the category (test Koha, 26.11,
/// 2026-12-11: <c>[{"context":{"item_type_id":"*","library_id":"*","patron_category_id":"*"},"renewalsallowed":"10"}]</c>).
/// </remarks>
internal sealed partial class KohaGetRenewalsAllowedAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaGetRenewalsAllowedAdapter> logger) : IGetRenewalsAllowedGateway
{
    private const string Rule = "renewalsallowed";

    public async Task<GetRenewalsAllowedGatewayResult> GetRenewalsAllowedAsync(string patronTypeCode, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(patronTypeCode);

        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(options.Value.ApiBaseAddress, $"circulation_rules?patron_category_id={Uri.EscapeDataString(patronTypeCode)}&rules={Rule}"));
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
            return ReadEntry(answer) is { } entry
                ? GetRenewalsAllowedGatewayResult.Read(entry.TryGetValue(Rule, out var value) ? KohaRuleNumber.WholeNumber(value) : null)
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
    /// The properties of the one entry of a JSON array, or <c>null</c> when the answer is not an array of exactly one
    /// JSON object, which effective mode always returns.
    /// </summary>
    private static IReadOnlyDictionary<string, JsonElement>? ReadEntry(JsonDocument? answer) =>
        answer?.RootElement is { ValueKind: JsonValueKind.Array } entries
        && entries.GetArrayLength() == 1
        && entries[0].ValueKind == JsonValueKind.Object
            ? ReadableJson.Properties(entries[0])
            : null;

    private GetRenewalsAllowedGatewayResult Failed(KohaFailure failure, int? statusCode)
    {
        LogFailure(KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode);
        return GetRenewalsAllowedGatewayResult.Failed(failure switch
        {
            KohaFailure.AuthenticationFailed => GetRenewalsAllowedOutcome.AuthenticationFailed,
            KohaFailure.Unavailable => GetRenewalsAllowedOutcome.Unavailable,
            _ => GetRenewalsAllowedOutcome.InvalidResponse,
        });
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha listCirculationRules failed in loans.list: {ErrorCode}, Koha status {KohaStatus}.")]
    private partial void LogFailure(string errorCode, int? kohaStatus);
}
