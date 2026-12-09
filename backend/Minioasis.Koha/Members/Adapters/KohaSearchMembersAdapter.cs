using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Results;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Members.Adapters;

/// <summary>
/// Searches Koha's patrons with one <c>listPatrons</c> request, and translates Koha's answer into an outcome (brief
/// 006, part 3; ER-010).
/// </summary>
/// <remarks>
/// The request is built here and not by the generated client, for the reasons of <see cref="KohaGetMemberAdapter"/>:
/// the generated method cannot send <c>x-koha-embed</c>, and it reads the whole answer into the generated type. It
/// also does not return the header <c>X-Total-Count</c>. The path and the parameters come from <c>listPatrons</c> in
/// <c>contracts/patrons.openapi.json</c> (EX-001). The query joins the four ways of a match with "or" and leaves out
/// the excluded categories with <c>-not_in</c>; brief 006, part 4, records how the test Koha (26.11) answered it.
/// The URL holds the search text, so no log line of this class holds the URL.
/// </remarks>
internal sealed partial class KohaSearchMembersAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaSearchMembersAdapter> logger) : ISearchMembersGateway
{
    private const string TotalCountHeader = "X-Total-Count";
    private const string Order = "+me.surname,+me.firstname,+me.patron_id";

    public async Task<SearchMembersGatewayResult> SearchMembersAsync(
        MemberSearch search,
        IReadOnlyCollection<string> excludedCategoryCodes,
        int limit,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(search);
        ArgumentNullException.ThrowIfNull(excludedCategoryCodes);

        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        var query = Query(search, excludedCategoryCodes).ToJsonString();
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(
                options.Value.ApiBaseAddress,
                $"patrons?q={Uri.EscapeDataString(query)}&_per_page={limit.ToString(CultureInfo.InvariantCulture)}"
                + $"&_order_by={Uri.EscapeDataString(Order)}"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add(KohaPatronJson.EmbedHeader, KohaPatronJson.ExtendedAttributes);

        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            if (status != 200)
            {
                return Failed(KohaStatusFailureMapper.ToFailure(status), status);
            }

            using var patrons = await KohaJsonBody.ReadAsync(response, cancellationToken);
            return ReadMembers(patrons) is { } members && TotalCount(response) is { } total && total >= members.Count
                ? SearchMembersGatewayResult.Listed(total, members)
                : Failed(KohaFailure.InvalidResponse, statusCode: 200);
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
    /// The query of brief 006, part 3, rule 2, without the excluded categories (rule 3). The IC condition is one object,
    /// because Koha found nothing when its two parts were joined with <c>-and</c> (brief 006, part 4).
    /// </summary>
    private static JsonObject Query(MemberSearch search, IReadOnlyCollection<string> excludedCategoryCodes)
    {
        var ways = new JsonArray();
        if (search.CardNumber is { } cardNumber)
        {
            ways.Add(new JsonObject { ["me.cardnumber"] = cardNumber });
        }

        if (search.Ic is { } ic)
        {
            ways.Add(new JsonObject { ["extended_attributes.code"] = KohaPatronAttributeTypes.Ic, ["extended_attributes.attribute"] = ic });
        }

        ways.Add(new JsonObject { ["me.phone"] = Contains(search.Text) });
        var words = new JsonArray();
        foreach (var word in search.NameWords)
        {
            words.Add(new JsonObject
            {
                ["-or"] = new JsonArray
                {
                    new JsonObject { ["me.firstname"] = Contains(word) },
                    new JsonObject { ["me.surname"] = Contains(word) },
                    new JsonObject { ["me.other_name"] = Contains(word) },
                },
            });
        }

        ways.Add(new JsonObject { ["-and"] = words });

        var query = new JsonObject { ["-or"] = ways };
        if (excludedCategoryCodes.Count > 0)
        {
            query["me.category_id"] = new JsonObject
            {
                ["-not_in"] = new JsonArray([.. excludedCategoryCodes.Select(code => JsonValue.Create(code))]),
            };
        }

        return query;
    }

    /// <summary>
    /// A <c>-like</c> condition that the value contains <paramref name="text"/>. The backslash, <c>%</c>, and <c>_</c> of
    /// the text are escaped with a backslash, so that each matches only itself (test Koha, 26.11, 2026-12-08).
    /// </summary>
    private static JsonObject Contains(string text)
    {
        var escaped = text
            .Replace(@"\", @"\\", StringComparison.Ordinal)
            .Replace("%", @"\%", StringComparison.Ordinal)
            .Replace("_", @"\_", StringComparison.Ordinal);
        return new JsonObject { ["-like"] = $"%{escaped}%" };
    }

    /// <summary>The number of all matches, or <c>null</c> when the header is missing or not a number of 0 or more.</summary>
    private static int? TotalCount(HttpResponseMessage response) =>
        response.Headers.TryGetValues(TotalCountHeader, out var values)
        && values.SingleOrDefault() is { } value
        && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var total)
            ? total
            : null;

    /// <summary>
    /// A JSON array of patrons, each with a <c>patron_id</c> above 0, a <c>category_id</c> that is a string that is not
    /// empty, and a boolean <c>expired</c>. Every other field is passed on when it is a string that is not empty and
    /// as <c>null</c> otherwise. Anything else, or a string that cannot be read, is an invalid response (<c>null</c>).
    /// </summary>
    private static List<FoundMember>? ReadMembers(JsonDocument? document)
    {
        if (document?.RootElement is not { ValueKind: JsonValueKind.Array } patrons)
        {
            return null;
        }

        try
        {
            var members = new List<FoundMember>();
            foreach (var patron in patrons.EnumerateArray())
            {
                if (patron.ValueKind != JsonValueKind.Object
                    || !patron.TryGetProperty("patron_id", out var patronId)
                    || patronId.ValueKind != JsonValueKind.Number
                    || !patronId.TryGetInt32(out var number)
                    || number <= 0
                    || KohaPatronJson.Text(patron, "category_id") is not { } categoryCode
                    || !patron.TryGetProperty("expired", out var expired)
                    || expired.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                {
                    return null;
                }

                members.Add(new FoundMember(
                    number.ToString(CultureInfo.InvariantCulture),
                    CardNumber: KohaPatronJson.Text(patron, "cardnumber"),
                    FirstName: KohaPatronJson.Text(patron, "firstname"),
                    LastName: KohaPatronJson.Text(patron, "surname"),
                    ChineseName: KohaPatronJson.Text(patron, "other_name"),
                    Ic: KohaPatronJson.Ic(patron),
                    Mobile: KohaPatronJson.Text(patron, "phone"),
                    CategoryCode: categoryCode,
                    ExpiryDate: KohaPatronJson.Text(patron, "expiry_date"),
                    Expired: expired.GetBoolean()));
            }

            return members;
        }
        catch (InvalidOperationException)
        {
            // System.Text.Json throws InvalidOperationException when a property name or a string value holds an
            // unpaired surrogate escape such as \ud800, or bytes that are not valid UTF-8.
            return null;
        }
    }

    private SearchMembersGatewayResult Failed(KohaFailure failure, int? statusCode)
    {
        LogFailure(KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode);
        return SearchMembersGatewayResult.Failed(KohaFailureListOutcomeMapper.ToListOutcome(failure));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha listPatrons failed in members.search: {ErrorCode}, Koha status {KohaStatus}.")]
    private partial void LogFailure(string errorCode, int? kohaStatus);
}
