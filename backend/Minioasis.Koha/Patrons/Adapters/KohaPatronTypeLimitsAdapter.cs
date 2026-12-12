using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Shared.Results;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Generated.CirculationRules;
using Minioasis.Koha.Generated.CirculationRules.Contracts;
using Minioasis.Koha.Patrons.Mappers;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Minioasis.Koha.Patrons.Adapters;

/// <summary>
/// Reads the circulation rules of the patron types from Koha (<c>listCirculationRules</c>) and sets the nine rules
/// of one patron type (<c>setCirculationRules</c>), and translates Koha's answers into outcomes (brief 004, part 3;
/// brief 023, part 3; ER-010).
/// </summary>
internal sealed partial class KohaPatronTypeLimitsAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaPatronTypeLimitsAdapter> logger) : IListPatronTypeLimitsGateway, ISetPatronTypeLimitsGateway
{
    /// <summary>
    /// The path and query of <c>listCirculationRules</c> in <c>contracts/circulation_rules.openapi.json</c>: all rules,
    /// not the effective ones, without a paging parameter, because Koha does not divide this list into pages
    /// (brief 004, part 4).
    /// </summary>
    private const string ListRulesPathAndQuery = "circulation_rules?effective=false";

    /// <summary>The value of <c>library_id</c> and <c>item_type_id</c> in a rule for all libraries and all item types.</summary>
    private const string All = "*";

    /// <summary>
    /// Sends <c>GET /circulation_rules?effective=false</c> without a body and reads the entries by hand.
    /// </summary>
    /// <remarks>
    /// The request is sent on the shared Koha client, not through the generated method: that method returns only the
    /// generated entries, which cannot tell an entry without <c>context</c> from one with an empty <c>context</c>
    /// (brief 004, part 7). The path, the query, and the header are those of the operation in the focused contract.
    /// The bearer handler sends this GET once more after a 401 (EX-009).
    /// </remarks>
    public async Task<ListGatewayResult<PatronTypeRuleEntry>> ListPatronTypeLimitsAsync(CancellationToken cancellationToken)
    {
        var httpClient = httpClientFactory.CreateClient(KohaClientNames.Api);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(options.Value.ApiBaseAddress, ListRulesPathAndQuery));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            var statusCode = (int)response.StatusCode;
            if (response.StatusCode != HttpStatusCode.OK)
            {
                return ListFailed(KohaStatusFailureMapper.ToFailure(statusCode), statusCode);
            }

            var body = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            return KohaCirculationRuleLimitsMapper.TryMap(body, out var limitsByCode)
                ? ListGatewayResult<PatronTypeRuleEntry>.Listed(
                    [.. limitsByCode.Select(pair => new PatronTypeRuleEntry(pair.Key, pair.Value))])
                : ListFailed(KohaFailure.InvalidResponse, statusCode);
        }
        catch (KohaAuthenticationException)
        {
            return ListFailed(KohaFailure.AuthenticationFailed, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return ListFailed(KohaFailure.Unavailable, statusCode: null);
        }
        catch (TimeoutException)
        {
            return ListFailed(KohaFailure.Unavailable, statusCode: null);
        }
    }

    /// <summary>
    /// Sends <c>PUT /circulation_rules</c> exactly one time (EX-010), with the context of the patron type for all
    /// libraries and all item types, and exactly the nine rules of brief 004, part 3, and brief 023, part 3.
    /// </summary>
    public async Task<PatronTypeWriteOutcome> SetPatronTypeLimitsAsync(
        string patronTypeCode,
        PatronTypeLimits limits,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(patronTypeCode);
        ArgumentNullException.ThrowIfNull(limits);

        var client = new GeneratedKohaCirculationRuleClient(httpClientFactory.CreateClient(KohaClientNames.Api))
        {
            BaseUrl = options.Value.ApiBaseAddress.AbsoluteUri,
        };

        try
        {
            var answer = await client.SetCirculationRulesAsync(ToRuleSet(patronTypeCode, limits), cancellationToken);
            return answer is JsonElement { ValueKind: JsonValueKind.Object }
                ? PatronTypeWriteOutcome.Written
                : SetFailed(patronTypeCode, KohaFailure.InvalidResponse, statusCode: 200, kohaErrorCode: null);
        }
        catch (KohaServiceException exception)
        {
            return SetFailed(
                patronTypeCode,
                KohaStatusFailureMapper.ToFailure(exception.StatusCode),
                exception.StatusCode,
                (exception as KohaServiceException<Error>)?.Result?.Error_code);
        }
        catch (KohaAuthenticationException)
        {
            return SetFailed(patronTypeCode, KohaFailure.AuthenticationFailed, statusCode: null, kohaErrorCode: null);
        }
        catch (HttpRequestException)
        {
            return SetFailed(patronTypeCode, KohaFailure.Unavailable, statusCode: null, kohaErrorCode: null);
        }
        catch (TimeoutException)
        {
            return SetFailed(patronTypeCode, KohaFailure.Unavailable, statusCode: null, kohaErrorCode: null);
        }
    }

    /// <summary>
    /// The rule set of brief 004, part 3, "What Minioasis sends to Koha": the context, and the nine rules as further
    /// properties, which is how Koha's contract types them (brief 004, part 7).
    /// </summary>
    private static Circulation_rules ToRuleSet(string patronTypeCode, PatronTypeLimits limits) =>
        new()
        {
            Context = new Context
            {
                Patron_category_id = patronTypeCode,
                Library_id = All,
                Item_type_id = All,
            },
            AdditionalProperties = new Dictionary<string, object>
            {
                ["maxissueqty"] = limits.BookLimit,
                ["issuelength"] = limits.LoanDays,
                ["lengthunit"] = "days",
                ["renewalsallowed"] = limits.Renewals,
                ["renewalperiod"] = limits.RenewalDays,
                ["fine"] = limits.FinePerDay,
                ["chargeperiod"] = 1,
                ["reservesallowed"] = limits.ReservationsAllowed,
                ["holds_pickup_period"] = limits.PickupDays,
            },
        };

    private ListGatewayResult<PatronTypeRuleEntry> ListFailed(KohaFailure failure, int? statusCode)
    {
        LogListFailure(KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode);
        return ListGatewayResult<PatronTypeRuleEntry>.Failed(KohaFailureListOutcomeMapper.ToListOutcome(failure));
    }

    private PatronTypeWriteOutcome SetFailed(
        string patronTypeCode,
        KohaFailure failure,
        int? statusCode,
        string? kohaErrorCode)
    {
        LogSetFailure(patronTypeCode, KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode, KohaErrorCodeLogFilter.Filter(kohaErrorCode));
        return KohaFailurePatronTypeWriteOutcomeMapper.ToPatronTypeWriteOutcome(failure);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha listCirculationRules failed: {ErrorCode}, Koha status {KohaStatus}.")]
    private partial void LogListFailure(string errorCode, int? kohaStatus);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha setCirculationRules for patron type {PatronTypeCode} failed: {ErrorCode}, Koha status {KohaStatus}, Koha error_code {KohaErrorCode}.")]
    private partial void LogSetFailure(string patronTypeCode, string errorCode, int? kohaStatus, string? kohaErrorCode);
}
