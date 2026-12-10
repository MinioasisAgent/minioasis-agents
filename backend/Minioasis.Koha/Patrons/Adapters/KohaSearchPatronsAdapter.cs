using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Shared.Models;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Patrons.Adapters;

/// <summary>
/// Reads one page of Koha's patrons with one <c>listPatrons</c> request, and translates Koha's answer into an outcome
/// (brief 006, part 3; brief 016, part 3; ER-010).
/// </summary>
/// <remarks>
/// The request is built here and not by the generated client, for the reasons of <see cref="KohaGetPatronAdapter"/>:
/// the generated method cannot send <c>x-koha-embed</c>, and it reads the whole answer into the generated type. It
/// also does not return the header <c>X-Total-Count</c>. The path and the parameters come from <c>listPatrons</c> in
/// <c>contracts/patrons.openapi.json</c> (EX-001). The query joins the four ways of a match with "or" and leaves out
/// the excluded categories with <c>-not_in</c>; brief 006, part 4, records how the test Koha (26.11) answered it.
/// Because the categories are left out inside Koha's query, Koha's <c>X-Total-Count</c> and its pages count only the
/// other patrons (brief 016, rule 4). With <c>x-koha-embed</c>, a column of the patron is named with <c>me.</c>, the
/// order included (test Koha, 26.11, 2026-12-10). The URL holds the search text, so no log line of this class holds
/// the URL.
/// </remarks>
internal sealed partial class KohaSearchPatronsAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaSearchPatronsAdapter> logger) : ISearchPatronsGateway
{
    private const string NameOrder = "+me.surname,+me.firstname,+me.patron_id";
    private const string NewestFirstOrder = "-me.patron_id";

    public async Task<SearchPatronsGatewayResult> SearchPatronsAsync(
        PatronSearch search,
        IReadOnlyCollection<string> excludedCategoryCodes,
        PatronOrder order,
        ListPage page,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(search);
        ArgumentNullException.ThrowIfNull(excludedCategoryCodes);
        ArgumentNullException.ThrowIfNull(page);

        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        var query = Query(search, excludedCategoryCodes);
        var orderBy = order switch
        {
            PatronOrder.NewestFirst => NewestFirstOrder,
            PatronOrder.ByName => NameOrder,
            _ => throw new ArgumentOutOfRangeException(nameof(order), order, "An unknown order."),
        };
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(
                options.Value.ApiBaseAddress,
                "patrons?"
                + (query.Count > 0 ? $"q={Uri.EscapeDataString(query.ToJsonString())}&" : string.Empty)
                + $"{KohaPaging.Query(page)}&_order_by={Uri.EscapeDataString(orderBy)}"));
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

            using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
            return ReadPatrons(answer) is { } patrons && KohaPaging.TotalCount(response) is { } total && total >= patrons.Count
                ? SearchPatronsGatewayResult.Listed(total, patrons)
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
    /// because Koha found nothing when its two parts were joined with <c>-and</c> (brief 006, part 4). A search that
    /// matches every patron has no condition on the four ways (brief 016, rule 1), so the query can be empty.
    /// </summary>
    private static JsonObject Query(PatronSearch search, IReadOnlyCollection<string> excludedCategoryCodes)
    {
        var query = new JsonObject();
        if (!search.MatchesEveryPatron)
        {
            query["-or"] = Ways(search);
        }

        if (excludedCategoryCodes.Count > 0)
        {
            query["me.category_id"] = new JsonObject
            {
                ["-not_in"] = new JsonArray([.. excludedCategoryCodes.Select(code => JsonValue.Create(code))]),
            };
        }

        return query;
    }

    /// <summary>The four ways of a match, of which a patron must match one.</summary>
    private static JsonArray Ways(PatronSearch search)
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
        return ways;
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

    /// <summary>
    /// A JSON array of patrons, each with a <c>patron_id</c> above 0, a <c>category_id</c> that is a string that is not
    /// empty, and a boolean <c>expired</c>. The gender is read as <see cref="KohaPatronJson.Gender"/> does. Every
    /// other field is passed on when it is a string that is not empty and as <c>null</c> otherwise. Anything else, or a string that cannot be read, is an invalid response (<c>null</c>).
    /// </summary>
    private static List<FoundPatron>? ReadPatrons(JsonDocument? document)
    {
        if (document?.RootElement is not { ValueKind: JsonValueKind.Array } array)
        {
            return null;
        }

        try
        {
            var patrons = new List<FoundPatron>();
            foreach (var patron in array.EnumerateArray())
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

                patrons.Add(new FoundPatron(
                    number.ToString(CultureInfo.InvariantCulture),
                    CardNumber: KohaPatronJson.Text(patron, "cardnumber"),
                    FirstName: KohaPatronJson.Text(patron, "firstname"),
                    LastName: KohaPatronJson.Text(patron, "surname"),
                    ChineseName: KohaPatronJson.Text(patron, "other_name"),
                    Ic: KohaPatronJson.Ic(patron),
                    Mobile: KohaPatronJson.Text(patron, "phone"),
                    CategoryCode: categoryCode,
                    Gender: KohaPatronJson.Gender(patron),
                    DateEnrolled: KohaPatronJson.Text(patron, "date_enrolled"),
                    ExpiryDate: KohaPatronJson.Text(patron, "expiry_date"),
                    Expired: expired.GetBoolean(),
                    Note: KohaPatronJson.Text(patron, "staff_notes")));
            }

            return patrons;
        }
        catch (InvalidOperationException)
        {
            // System.Text.Json throws InvalidOperationException when a property name or a string value holds an
            // unpaired surrogate escape such as \ud800, or bytes that are not valid UTF-8.
            return null;
        }
    }

    private SearchPatronsGatewayResult Failed(KohaFailure failure, int? statusCode)
    {
        LogFailure(KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode);
        return SearchPatronsGatewayResult.Failed(KohaFailureListOutcomeMapper.ToListOutcome(failure));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha listPatrons failed in patrons.search: {ErrorCode}, Koha status {KohaStatus}.")]
    private partial void LogFailure(string errorCode, int? kohaStatus);
}
