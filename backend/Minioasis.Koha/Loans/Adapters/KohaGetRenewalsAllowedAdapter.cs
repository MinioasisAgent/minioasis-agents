using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Minioasis.Koha.Loans.Adapters;

/// <summary>
/// Reads the effective rule <c>renewalsallowed</c> of a patron category from Koha with one <c>listCirculationRules</c>
/// request, and translates Koha's answer (brief 021, rule 10; ER-010).
/// </summary>
/// <remarks>
/// The request is built here and not by the generated client, because the generated entries cannot be read by the
/// test of brief 004, part 3. The path and the parameters come from <c>listCirculationRules</c> in
/// <c>contracts/circulation_rules.openapi.json</c> (EX-001). Without <c>effective=false</c>, Koha answers in effective
/// mode: one entry whose context is <c>*</c>, with the value that Koha applies to the category (test Koha, 26.11,
/// 2026-12-11: <c>[{"context":{"item_type_id":"*","library_id":"*","patron_category_id":"*"},"renewalsallowed":"10"}]</c>).
/// </remarks>
internal sealed class KohaGetRenewalsAllowedAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaGetRenewalsAllowedAdapter> logger) : IGetRenewalsAllowedGateway
{
    private const string Operation = "listCirculationRules in loans.list";
    private const string Rule = "renewalsallowed";

    public async Task<int?> GetRenewalsAllowedAsync(string patronTypeCode, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(patronTypeCode);

        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(options.Value.ApiBaseAddress, $"circulation_rules?patron_category_id={Uri.EscapeDataString(patronTypeCode)}&rules={Rule}"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await client.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        if (status != 200)
        {
            throw KohaFailures.Status(logger, Operation, status);
        }

        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        return ReadEntry(answer) is { } entry
            ? entry.TryGetValue(Rule, out var value) ? KohaRuleNumber.WholeNumber(value) : null
            : throw KohaFailures.InvalidAnswer(logger, Operation, status);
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
}
