using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Results;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Generated.CirculationRules;
using Minioasis.Koha.Generated.CirculationRules.Contracts;
using Minioasis.Koha.Members.Mappers;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Minioasis.Koha.Members.Adapters;

/// <summary>
/// Reads the circulation rules of the member types from Koha (<c>listCirculationRules</c>) and sets the seven rules
/// of one member type (<c>setCirculationRules</c>), and translates Koha's answers into outcomes (brief 004, part 3;
/// ER-010).
/// </summary>
internal sealed partial class KohaMemberTypeLimitsAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaMemberTypeLimitsAdapter> logger) : IListMemberTypeLimitsGateway, ISetMemberTypeLimitsGateway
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
    public async Task<ListGatewayResult<MemberTypeRuleEntry>> ListMemberTypeLimitsAsync(CancellationToken cancellationToken)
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
                ? ListGatewayResult<MemberTypeRuleEntry>.Listed(
                    [.. limitsByCode.Select(pair => new MemberTypeRuleEntry(pair.Key, pair.Value))])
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
    /// Sends <c>PUT /circulation_rules</c> exactly one time (EX-010), with the context of the member type for all
    /// libraries and all item types, and exactly the seven rules of brief 004, part 3.
    /// </summary>
    public async Task<MemberTypeWriteOutcome> SetMemberTypeLimitsAsync(
        string memberTypeCode,
        MemberTypeLimits limits,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(memberTypeCode);
        ArgumentNullException.ThrowIfNull(limits);

        var client = new GeneratedKohaCirculationRuleClient(httpClientFactory.CreateClient(KohaClientNames.Api))
        {
            BaseUrl = options.Value.ApiBaseAddress.AbsoluteUri,
        };

        try
        {
            var answer = await client.SetCirculationRulesAsync(ToRuleSet(memberTypeCode, limits), cancellationToken);
            return answer is JsonElement { ValueKind: JsonValueKind.Object }
                ? MemberTypeWriteOutcome.Written
                : SetFailed(memberTypeCode, KohaFailure.InvalidResponse, statusCode: 200, kohaErrorCode: null);
        }
        catch (KohaServiceException exception)
        {
            return SetFailed(
                memberTypeCode,
                KohaStatusFailureMapper.ToFailure(exception.StatusCode),
                exception.StatusCode,
                (exception as KohaServiceException<Error>)?.Result?.Error_code);
        }
        catch (KohaAuthenticationException)
        {
            return SetFailed(memberTypeCode, KohaFailure.AuthenticationFailed, statusCode: null, kohaErrorCode: null);
        }
        catch (HttpRequestException)
        {
            return SetFailed(memberTypeCode, KohaFailure.Unavailable, statusCode: null, kohaErrorCode: null);
        }
        catch (TimeoutException)
        {
            return SetFailed(memberTypeCode, KohaFailure.Unavailable, statusCode: null, kohaErrorCode: null);
        }
    }

    /// <summary>
    /// The rule set of brief 004, part 3, "What Minioasis sends to Koha": the context, and the seven rules as further
    /// properties, which is how Koha's contract types them (brief 004, part 7).
    /// </summary>
    private static Circulation_rules ToRuleSet(string memberTypeCode, MemberTypeLimits limits) =>
        new()
        {
            Context = new Context
            {
                Patron_category_id = memberTypeCode,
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
            },
        };

    private ListGatewayResult<MemberTypeRuleEntry> ListFailed(KohaFailure failure, int? statusCode)
    {
        LogListFailure(KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode);
        return ListGatewayResult<MemberTypeRuleEntry>.Failed(KohaFailureListOutcomeMapper.ToListOutcome(failure));
    }

    private MemberTypeWriteOutcome SetFailed(
        string memberTypeCode,
        KohaFailure failure,
        int? statusCode,
        string? kohaErrorCode)
    {
        LogSetFailure(memberTypeCode, KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode, KohaErrorCodeLogFilter.Filter(kohaErrorCode));
        return KohaFailureMemberTypeWriteOutcomeMapper.ToMemberTypeWriteOutcome(failure);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha listCirculationRules failed: {ErrorCode}, Koha status {KohaStatus}.")]
    private partial void LogListFailure(string errorCode, int? kohaStatus);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha setCirculationRules for member type {MemberTypeCode} failed: {ErrorCode}, Koha status {KohaStatus}, Koha error_code {KohaErrorCode}.")]
    private partial void LogSetFailure(string memberTypeCode, string errorCode, int? kohaStatus, string? kohaErrorCode);
}
