using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Koha.Generated.CirculationRules;
using Minioasis.Koha.Generated.CirculationRules.Contracts;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Minioasis.Koha.Patrons.Adapters;

/// <summary>
/// Reads the circulation rules of the patron types from Koha (<c>listCirculationRules</c>) and sets the eleven rules
/// of one patron type (<c>setCirculationRules</c>), and translates Koha's answers (brief 004, part 3;
/// brief 023, part 3; brief 051, rules 2 and 3; ER-010).
/// </summary>
internal sealed class KohaPatronTypeLimitsAdapter(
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

    /// <summary>Koha's rule of the fine cap of a patron type, "Overdue fines cap" (brief 051, decision 2).</summary>
    private const string FineCapRule = "overduefinescap";

    /// <summary>
    /// Koha's rule "Cap fine at replacement price" of a patron type, which stops each late fine at the copy's price
    /// (brief 051, rule 2, and decision 3).
    /// </summary>
    private const string PriceLimitRule = "cap_fine_to_replacement_price";

    /// <summary>The longest fine string that is usable.</summary>
    private const int MaximumFineLength = 12;

    /// <summary>
    /// Sends <c>GET /circulation_rules?effective=false</c> without a body and reads the entries by hand, as brief 004,
    /// part 3, "How the rules are read for the list", says. The limits of every patron type that has an entry for all
    /// libraries and all item types are read, keyed by its code, compared with regard to letter case; when Koha sends
    /// two such entries, the first counts. Every other entry is ignored, also Koha's default rule. An answer that is not
    /// a JSON array, or an entry that is not a JSON object or has no <c>context</c> object, is an invalid response.
    /// </summary>
    /// <remarks>
    /// The request is sent on the shared Koha client, not through the generated method: that method returns only the
    /// generated entries, which cannot tell an entry without <c>context</c> from one with an empty <c>context</c>
    /// (brief 004, part 7). The path, the query, and the header are those of the operation in the focused contract.
    /// The bearer handler sends this GET once more after a 401 (EX-009). The loan days, the renewal days, and the fine
    /// are counted in days only when <c>lengthunit</c> is <c>days</c>, and the fine is per day only when
    /// <c>chargeperiod</c> is the string <c>1</c> or a JSON number whose value is 1 (brief 004, part 3). The
    /// reservations and the pickup days are whole numbers that depend on no other rule: Koha counts the pickup days in
    /// days whatever <c>lengthunit</c> holds (brief 023, part 3). The fine cap is read by the same test as the fine, is
    /// usable only above 0, and depends on no other rule, because Koha applies it whatever <c>lengthunit</c> and
    /// <c>chargeperiod</c> hold (brief 051, rule 3). The price limit is on only when
    /// <c>cap_fine_to_replacement_price</c> is the string <c>1</c> or a JSON number whose value is 1 (brief 051, rule 3).
    /// </remarks>
    public async Task<IReadOnlyList<PatronTypeRuleEntry>> ListPatronTypeLimitsAsync(CancellationToken cancellationToken)
    {
        var httpClient = httpClientFactory.CreateClient(KohaClientNames.Api);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(options.Value.ApiBaseAddress, ListRulesPathAndQuery));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await httpClient.SendAsync(request, cancellationToken);
        var statusCode = (int)response.StatusCode;
        if (response.StatusCode != HttpStatusCode.OK)
        {
            throw KohaFailures.Status(logger, "listCirculationRules", statusCode);
        }

        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Array } entries)
        {
            throw KohaFailures.InvalidAnswer(logger, "listCirculationRules", statusCode);
        }

        var limits = new Dictionary<string, StoredPatronTypeLimits>(StringComparer.Ordinal);
        foreach (var entry in entries.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object
                || !entry.TryGetProperty("context", out var context)
                || context.ValueKind != JsonValueKind.Object)
            {
                throw KohaFailures.InvalidAnswer(logger, "listCirculationRules", statusCode);
            }

            if (Text(context, "patron_category_id") is not { } code
                || code == All
                || Text(context, "library_id") != All
                || Text(context, "item_type_id") != All)
            {
                continue;
            }

            var inDays = Text(entry, "lengthunit") == "days";
            var chargedEachDay = IsOne(entry, "chargeperiod");
            limits.TryAdd(code, new StoredPatronTypeLimits(
                BookLimit: WholeNumber(entry, "maxissueqty"),
                LoanDays: inDays ? WholeNumber(entry, "issuelength") : null,
                Renewals: WholeNumber(entry, "renewalsallowed"),
                RenewalDays: inDays ? WholeNumber(entry, "renewalperiod") : null,
                FinePerDay: inDays && chargedEachDay ? Amount(entry, "fine") : null,
                ReservationsAllowed: WholeNumber(entry, "reservesallowed"),
                PickupDays: WholeNumber(entry, "holds_pickup_period"),
                FineCap: Amount(entry, FineCapRule) is > 0m and var fineCap ? fineCap : null,
                FineStopsAtPrice: IsOne(entry, PriceLimitRule)));
        }

        return [.. limits.Select(pair => new PatronTypeRuleEntry(pair.Key, pair.Value))];
    }

    /// <summary>
    /// Sends <c>PUT /circulation_rules</c> exactly one time (EX-010), with the context of the patron type for all
    /// libraries and all item types, and exactly the nine rules of brief 004, part 3, and brief 023, part 3,
    /// <c>overduefinescap</c>, and <c>cap_fine_to_replacement_price</c> (brief 051, rule 2). A fine cap of null is sent
    /// as JSON <c>null</c>, with which Koha deletes the type's own rule (<c>Koha/CirculationRules.pm</c>,
    /// <c>set_rule</c>). The price limit is sent as the number 1 when it is on, and 0 when it is off.
    /// </summary>
    public async Task SetPatronTypeLimitsAsync(
        string patronTypeCode,
        PatronTypeLimits limits,
        decimal? fineCap,
        bool fineStopsAtPrice,
        CancellationToken cancellationToken)
    {
        var client = new GeneratedKohaCirculationRuleClient(httpClientFactory.CreateClient(KohaClientNames.Api))
        {
            BaseUrl = options.Value.ApiBaseAddress.AbsoluteUri,
        };

        try
        {
            // The context, and the eleven rules as further properties, which is how Koha's contract types them (brief
            // 004, part 7).
            var ruleSet = new Circulation_rules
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
                    [FineCapRule] = fineCap!,
                    [PriceLimitRule] = fineStopsAtPrice ? 1 : 0,
                },
            };
            var answer = await client.SetCirculationRulesAsync(ruleSet, cancellationToken);
            if (answer is not JsonElement { ValueKind: JsonValueKind.Object })
            {
                throw KohaFailures.InvalidAnswer(logger, SetOperation(patronTypeCode), 200);
            }
        }
        catch (KohaServiceException exception)
        {
            throw KohaFailures.Status(
                logger,
                SetOperation(patronTypeCode),
                exception.StatusCode,
                KohaErrorCodeLogFilter.Filter((exception as KohaServiceException<Error>)?.Result?.Error_code));
        }
    }

    private static string SetOperation(string patronTypeCode) => $"setCirculationRules for patron type {patronTypeCode}";

    /// <summary>Whether the rule <paramref name="rule"/> is the string <c>1</c> or a JSON number whose value is 1.</summary>
    private static bool IsOne(JsonElement entry, string rule) =>
        entry.TryGetProperty(rule, out var value)
        && (value.ValueKind == JsonValueKind.String
            ? value.GetString() == "1"
            : value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number) && number == 1);

    /// <summary>A string of 1 to 9 ASCII digits, or a JSON number without a fraction from 0 to 999999999.</summary>
    private static int? WholeNumber(JsonElement entry, string rule) =>
        entry.TryGetProperty(rule, out var value) ? KohaRuleNumber.WholeNumber(value) : null;

    /// <summary>
    /// The amount of the rule <paramref name="rule"/>, such as the fine: a string of at most 12 characters of ASCII
    /// digits with at most one <c>.</c> and at least one digit, or a JSON number of 0 or more. The trailing zeros that
    /// Koha's database adds are removed, so that <c>0.500000</c> is 0.5.
    /// </summary>
    private static decimal? Amount(JsonElement entry, string rule)
    {
        if (!entry.TryGetProperty(rule, out var value))
        {
            return null;
        }

        decimal? fine = null;
        if (value.ValueKind == JsonValueKind.String
            && value.GetString() is { Length: <= MaximumFineLength } text
            && text.All(character => char.IsAsciiDigit(character) || character == '.')
            && text.Count(character => character == '.') <= 1
            && text.Any(char.IsAsciiDigit))
        {
            fine = decimal.Parse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
        }
        else if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number) && number >= 0)
        {
            fine = number;
        }

        return fine / 1.0000000000000000000000000000m;
    }

    private static string? Text(JsonElement json, string name) =>
        json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
