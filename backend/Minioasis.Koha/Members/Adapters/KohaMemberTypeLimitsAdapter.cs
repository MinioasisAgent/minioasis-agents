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
    public async Task<ListMemberTypeLimitsGatewayResult> ListMemberTypeLimitsAsync(CancellationToken cancellationToken)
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
                return ListFailed(ToListOutcome(Translate(statusCode)), statusCode);
            }

            var body = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            return KohaCirculationRuleLimitsMapper.TryMap(body, out var limitsByCode)
                ? ListMemberTypeLimitsGatewayResult.Listed(limitsByCode)
                : ListFailed(ListMemberTypeLimitsOutcome.InvalidResponse, statusCode);
        }
        catch (KohaAuthenticationException)
        {
            return ListFailed(ListMemberTypeLimitsOutcome.AuthenticationFailed, statusCode: null);
        }
        catch (HttpRequestException exception)
        {
            LogListUnreachable(exception.HttpRequestError);
            return ListMemberTypeLimitsGatewayResult.Failed(ListMemberTypeLimitsOutcome.Unavailable);
        }
        catch (TimeoutException)
        {
            return ListFailed(ListMemberTypeLimitsOutcome.Unavailable, statusCode: null);
        }
    }

    /// <summary>
    /// Sends <c>PUT /circulation_rules</c> exactly one time (EX-010), with the context of the member type for all
    /// libraries and all item types, and exactly the seven rules of brief 004, part 3.
    /// </summary>
    public async Task<SetMemberTypeLimitsOutcome> SetMemberTypeLimitsAsync(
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
                ? SetMemberTypeLimitsOutcome.Set
                : SetFailed(memberTypeCode, SetMemberTypeLimitsOutcome.InvalidResponse, statusCode: 200, errorCode: null);
        }
        catch (KohaServiceException exception)
        {
            return SetFailed(
                memberTypeCode,
                ToSetOutcome(Translate(exception.StatusCode)),
                exception.StatusCode,
                (exception as KohaServiceException<Error>)?.Result?.Error_code);
        }
        catch (KohaAuthenticationException)
        {
            return SetFailed(memberTypeCode, SetMemberTypeLimitsOutcome.AuthenticationFailed, statusCode: null, errorCode: null);
        }
        catch (HttpRequestException exception)
        {
            LogSetUnreachable(memberTypeCode, exception.HttpRequestError);
            return SetMemberTypeLimitsOutcome.Unavailable;
        }
        catch (TimeoutException)
        {
            return SetFailed(memberTypeCode, SetMemberTypeLimitsOutcome.Unavailable, statusCode: null, errorCode: null);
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

    /// <summary>
    /// The last three rows of the translation table of brief 004, part 3, which are the same for every operation, for
    /// an answer of Koha that is not the expected 200. A 401 on the read arrives here only after the one retry.
    /// </summary>
    private static KohaFailure Translate(int statusCode) => statusCode switch
    {
        401 or 403 => KohaFailure.AuthenticationFailed,
        429 or (>= 500 and <= 599) => KohaFailure.Unavailable,
        _ => KohaFailure.InvalidResponse,
    };

    private static ListMemberTypeLimitsOutcome ToListOutcome(KohaFailure failure) => failure switch
    {
        KohaFailure.AuthenticationFailed => ListMemberTypeLimitsOutcome.AuthenticationFailed,
        KohaFailure.Unavailable => ListMemberTypeLimitsOutcome.Unavailable,
        _ => ListMemberTypeLimitsOutcome.InvalidResponse,
    };

    private static SetMemberTypeLimitsOutcome ToSetOutcome(KohaFailure failure) => failure switch
    {
        KohaFailure.AuthenticationFailed => SetMemberTypeLimitsOutcome.AuthenticationFailed,
        KohaFailure.Unavailable => SetMemberTypeLimitsOutcome.Unavailable,
        _ => SetMemberTypeLimitsOutcome.InvalidResponse,
    };

    private ListMemberTypeLimitsGatewayResult ListFailed(ListMemberTypeLimitsOutcome outcome, int? statusCode)
    {
        LogListFailure(outcome, statusCode);
        return ListMemberTypeLimitsGatewayResult.Failed(outcome);
    }

    private SetMemberTypeLimitsOutcome SetFailed(
        string memberTypeCode,
        SetMemberTypeLimitsOutcome outcome,
        int? statusCode,
        string? errorCode)
    {
        LogSetFailure(memberTypeCode, outcome, statusCode, errorCode);
        return outcome;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha listCirculationRules failed: {Outcome}, Koha status {StatusCode}.")]
    private partial void LogListFailure(ListMemberTypeLimitsOutcome outcome, int? statusCode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha listCirculationRules could not reach Koha: {HttpRequestError}.")]
    private partial void LogListUnreachable(HttpRequestError httpRequestError);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha setCirculationRules for member type {MemberTypeCode} failed: {Outcome}, Koha status {StatusCode}, error_code {ErrorCode}.")]
    private partial void LogSetFailure(string memberTypeCode, SetMemberTypeLimitsOutcome outcome, int? statusCode, string? errorCode);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha setCirculationRules for member type {MemberTypeCode} could not reach Koha: {HttpRequestError}.")]
    private partial void LogSetUnreachable(string memberTypeCode, HttpRequestError httpRequestError);

    /// <summary>The three failures that every Koha operation of this adapter can have.</summary>
    private enum KohaFailure
    {
        AuthenticationFailed = 1,
        Unavailable,
        InvalidResponse,
    }
}
