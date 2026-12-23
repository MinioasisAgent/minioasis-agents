using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Models;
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
/// Reads one page of Koha's patrons with one <c>listPatrons</c> request, and translates Koha's answer (brief 006, part 3; brief 016, part 3; brief 025, part 3; ER-010).
/// </summary>
/// <remarks>
/// The request is built here and not by the generated client, for the reasons of <see cref="KohaGetPatronAdapter"/>:
/// the generated method cannot send <c>x-koha-embed</c>, and it reads the whole answer into the generated type. It
/// also does not return the header <c>X-Total-Count</c>. The path and the parameters come from <c>listPatrons</c> in
/// <c>contracts/patrons.openapi.json</c> (EX-001). The query joins the four ways of a match with "or" and leaves out
/// the excluded categories with <c>-not_in</c>; brief 006, part 4, records how the test Koha (26.11) answered it.
/// Because the categories are left out inside Koha's query, Koha's <c>X-Total-Count</c> and its pages count only the
/// other patrons (brief 016, rule 4). With <c>x-koha-embed</c>, a column of the patron is named with <c>me.</c>, the
/// order included (test Koha, 26.11, 2026-12-10). The advanced search joins its conditions with <c>-and</c>. The URL
/// holds the search values, so no log line of this class holds the URL. The same request embeds
/// <c>account_balance</c>, which the status of brief 030 needs (decision 8).
/// </remarks>
internal sealed class KohaSearchPatronsAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaSearchPatronsAdapter> logger) : ISearchPatronsGateway
{
    private const string Operation = "listPatrons in patrons.search";

    private const string NameOrder = "+me.surname,+me.firstname,+me.patron_id";
    private const string NewestFirstOrder = "-me.patron_id";
    private const string AccountBalance = "account_balance";

    public Task<ListedPage<FoundPatron>> SearchPatronsAsync(
        PatronSearch search,
        IReadOnlyCollection<string> excludedCategoryCodes,
        PatronOrder order,
        ListPage page,
        CancellationToken cancellationToken)
    {
        var query = new JsonObject();
        if (search.MatchesEveryPatron)
        {
            return ReadAsync(query, excludedCategoryCodes, order, page, cancellationToken);
        }

        // The four ways of a match, of which a patron must match one.
        var ways = new JsonArray();
        if (search.CardNumber is { } cardNumber)
        {
            ways.Add(new JsonObject { ["me.cardnumber"] = cardNumber });
        }

        if (search.IdNumber is { } idNumber)
        {
            ways.Add(new JsonObject { ["extended_attributes.code"] = KohaPatronAttributeTypes.IdNumber, ["extended_attributes.attribute"] = idNumber });
        }

        ways.Add(new JsonObject { ["me.phone"] = KohaQuery.Contains(search.Text) });
        var words = new JsonArray();
        foreach (var word in search.NameWords)
        {
            words.Add(new JsonObject
            {
                ["-or"] = new JsonArray
                {
                    new JsonObject { ["me.firstname"] = KohaQuery.Contains(word) },
                    new JsonObject { ["me.surname"] = KohaQuery.Contains(word) },
                    new JsonObject { ["me.other_name"] = KohaQuery.Contains(word) },
                },
            });
        }

        ways.Add(new JsonObject { ["-and"] = words });
        query["-or"] = ways;
        return ReadAsync(query, excludedCategoryCodes, order, page, cancellationToken);
    }

    /// <summary>
    /// The conditions of brief 025, part 3, rules 1 and 2, one for each filled field and one for each word of a text
    /// field, all of which a patron must meet. The ID is the patron attribute <c>IDNUMBER</c> (brief 054, rule 4): each
    /// word is one object with the attribute's code, so that every word must be in the same ID (test Koha, 26.11,
    /// 2026-12-12). A terminated patron is one with the attribute <c>TERMINATED</c> (brief 042, rule 1). Its code is compared with <c>=</c>, because a plain
    /// string matched no patron (brief 042, decision 3). The excluded categories are the last condition of <c>-and</c>, not
    /// a key beside it: with the key beside it, the ID and <c>TERMINATED</c> together found the patron in only some of
    /// the answers to the same request (test Koha, 26.11, 2026-12-20).
    /// </summary>
    public Task<ListedPage<FoundPatron>> SearchPatronsAsync(
        PatronAdvancedSearch search,
        IReadOnlyCollection<string> excludedCategoryCodes,
        PatronOrder order,
        ListPage page,
        CancellationToken cancellationToken)
    {
        var conditions = new JsonArray();
        if (search.CardNumber is { } cardNumber)
        {
            conditions.Add(new JsonObject { ["me.cardnumber"] = cardNumber });
        }

        foreach (var text in search.Texts)
        {
            foreach (var word in text.Words)
            {
                conditions.Add(text.Field == PatronTextField.IdNumber
                    ? new JsonObject { ["extended_attributes.code"] = KohaPatronAttributeTypes.IdNumber, ["extended_attributes.attribute"] = KohaQuery.Contains(word) }
                    : new JsonObject { [Column(text.Field)] = KohaQuery.Contains(word) });
            }
        }

        if (search.PatronTypeId is { } patronTypeId)
        {
            conditions.Add(new JsonObject { ["me.category_id"] = patronTypeId });
        }

        if (search.Gender is { } gender)
        {
            conditions.Add(new JsonObject { ["me.gender"] = gender == PatronGender.Male ? "M" : "F" });
        }

        if (search.DateEnrolled.IsFilled)
        {
            conditions.Add(new JsonObject { ["me.date_enrolled"] = KohaQuery.Between(search.DateEnrolled) });
        }

        if (search.ExpiryDate.IsFilled)
        {
            conditions.Add(new JsonObject { ["me.expiry_date"] = KohaQuery.Between(search.ExpiryDate) });
        }

        if (search.Terminated)
        {
            conditions.Add(new JsonObject { ["extended_attributes.code"] = new JsonObject { ["="] = KohaPatronAttributeTypes.Terminated } });
        }

        if (excludedCategoryCodes.Count > 0)
        {
            conditions.Add(new JsonObject { ["me.category_id"] = NotIn(excludedCategoryCodes) });
        }

        return ReadAsync(new JsonObject { ["-and"] = conditions }, [], order, page, cancellationToken);
    }

    /// <summary>
    /// Reads one page with <paramref name="query"/>, to which it adds the excluded categories with <c>-not_in</c> as a
    /// key (brief 006, rule 3). The advanced search passes none, because it adds them to its <c>-and</c>. An empty query
    /// is not sent.
    /// </summary>
    private async Task<ListedPage<FoundPatron>> ReadAsync(
        JsonObject query,
        IReadOnlyCollection<string> excludedCategoryCodes,
        PatronOrder order,
        ListPage page,
        CancellationToken cancellationToken)
    {
        if (excludedCategoryCodes.Count > 0)
        {
            query["me.category_id"] = NotIn(excludedCategoryCodes);
        }

        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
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
        request.Headers.Add(KohaPatronJson.EmbedHeader, $"{KohaPatronJson.ExtendedAttributes},{AccountBalance}");

        using var response = await client.SendAsync(request, cancellationToken);
        var status = (int)response.StatusCode;
        if (status != 200)
        {
            throw KohaFailures.Status(logger, Operation, status);
        }

        using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
        return ReadPatrons(answer) is { } patrons && KohaPaging.TotalCount(response) is { } total && total >= patrons.Count
            ? new ListedPage<FoundPatron>(total, patrons)
            : throw KohaFailures.InvalidAnswer(logger, Operation, status);
    }

    /// <summary>The condition that leaves out the patrons of the excluded categories (brief 006, rule 3).</summary>
    private static JsonObject NotIn(IReadOnlyCollection<string> excludedCategoryCodes) => new()
    {
        ["-not_in"] = new JsonArray([.. excludedCategoryCodes.Select(code => JsonValue.Create(code))]),
    };

    /// <summary>The column of Koha's patron that a text field searches, named with <c>me.</c> because of the embed.</summary>
    private static string Column(PatronTextField field) => field switch
    {
        PatronTextField.FirstName => "me.firstname",
        PatronTextField.LastName => "me.surname",
        PatronTextField.ChineseName => "me.other_name",
        PatronTextField.Mobile => "me.phone",
        PatronTextField.Email => "me.email",
        PatronTextField.AddressLine1 => "me.address",
        PatronTextField.AddressLine2 => "me.address2",
        PatronTextField.City => "me.city",
        PatronTextField.State => "me.state",
        PatronTextField.Postcode => "me.postal_code",
        PatronTextField.Country => "me.country",
        PatronTextField.Note => "me.staff_notes",
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, "A field without a column."),
    };

    /// <summary>
    /// A JSON array of patrons, each with a <c>patron_id</c> above 0, a <c>category_id</c> that is a string that is not
    /// empty, a boolean <c>expired</c>, and an <c>account_balance</c> that is a number or <c>null</c>, which is 0. The gender is read as <see cref="KohaPatronJson.Gender"/> does. Every
    /// other field is passed on when it is a string that is not empty and as <c>null</c> otherwise. Anything else is an invalid response (<c>null</c>).
    /// </summary>
    private static List<FoundPatron>? ReadPatrons(JsonDocument? document)
    {
        if (document?.RootElement is not { ValueKind: JsonValueKind.Array } array)
        {
            return null;
        }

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
                || expired.ValueKind is not (JsonValueKind.True or JsonValueKind.False)
                || !patron.TryGetProperty(AccountBalance, out var balance)
                || balance.ValueKind is not (JsonValueKind.Null or JsonValueKind.Number)
                || (balance.ValueKind == JsonValueKind.Number && !balance.TryGetDecimal(out _)))
            {
                return null;
            }

            patrons.Add(new FoundPatron(
                number.ToString(CultureInfo.InvariantCulture),
                CardNumber: KohaPatronJson.Text(patron, "cardnumber"),
                FirstName: KohaPatronJson.Text(patron, "firstname"),
                LastName: KohaPatronJson.Text(patron, "surname"),
                ChineseName: KohaPatronJson.Text(patron, "other_name"),
                IdNumber: KohaPatronJson.IdNumber(patron),
                Mobile: KohaPatronJson.Text(patron, "phone"),
                CategoryCode: categoryCode,
                Gender: KohaPatronJson.Gender(patron),
                DateEnrolled: KohaPatronJson.Text(patron, "date_enrolled"),
                ExpiryDate: KohaPatronJson.Text(patron, "expiry_date"),
                Expired: expired.GetBoolean(),
                Note: KohaPatronJson.Text(patron, "staff_notes"),
                Terminated: KohaPatronJson.Termination(patron) is not null,
                Balance: balance.ValueKind == JsonValueKind.Number ? balance.GetDecimal() : 0m));
        }

        return patrons;
    }
}
