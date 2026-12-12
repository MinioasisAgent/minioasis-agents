using Microsoft.Extensions.Logging;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Koha.Tests.Patrons.Adapters;

public sealed class KohaSearchPatronsAdapterTests
{
    private const string FullPatron = """
        {
          "patron_id": 51, "cardnumber": "219", "firstname": "Mei Ling", "surname": "Tan", "other_name": "陈美玲",
          "phone": "012-345 6789", "category_id": "M3", "gender": "F", "date_enrolled": "2026-12-05",
          "expiry_date": "2027-12-04", "expired": false, "staff_notes": "Pays in cash", "account_balance": 0,
          "extended_attributes": [ { "type": "GRP", "value": "x" }, { "type": "IC", "value": "900101011234" } ]
        }
        """;

    private const string EmptyPatron = """{ "patron_id": 52, "cardnumber": "", "firstname": null, "category_id": "OLD", "gender": "O", "staff_notes": "", "expired": true, "account_balance": null }""";

    [Fact]
    public async Task Rule_016_4_sends_one_query_for_the_page_that_joins_the_four_ways_with_or_and_leaves_out_the_staff_categories()
    {
        using var host = new KohaTestHost(api: Answer(() => Patrons("[]", "0")));

        await SearchAsync(host, " 0219 ", ["S1", "S2"], PatronOrder.ByName, Page(2, 30));

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("/api/v1/patrons", request.Uri.AbsolutePath);
        Assert.Equal(["extended_attributes,account_balance"], request.Headers.GetValues("x-koha-embed"));
        Assert.Null(request.Body);
        var query = Query(request.Uri);
        Assert.Equal("2", query["_page"]);
        Assert.Equal("30", query["_per_page"]);
        Assert.Equal("+me.surname,+me.firstname,+me.patron_id", query["_order_by"]);
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""
                    {
                      "-or": [
                        { "me.cardnumber": "219" },
                        { "extended_attributes.code": "IC", "extended_attributes.attribute": "0219" },
                        { "me.phone": { "-like": "%0219%" } },
                        { "-and": [ { "-or": [
                          { "me.firstname": { "-like": "%0219%" } },
                          { "me.surname": { "-like": "%0219%" } },
                          { "me.other_name": { "-like": "%0219%" } } ] } ] }
                      ],
                      "me.category_id": { "-not_in": [ "S1", "S2" ] }
                    }
                    """),
                JsonNode.Parse(query["q"])),
            query["q"]);
    }

    [Fact]
    public async Task Rule_016_1_3_and_4_an_empty_search_asks_for_every_patron_but_the_staff_categories_newest_first()
    {
        using var host = new KohaTestHost(api: Answer(() => Patrons("[]", "0")));

        await SearchAsync(host, "  ", ["S1"], PatronOrder.NewestFirst, Page(1, 100));

        var query = Query(Assert.Single(host.Api.Requests).Uri);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{ "me.category_id": { "-not_in": [ "S1" ] } }"""), JsonNode.Parse(query["q"])), query["q"]);
        Assert.Equal("-me.patron_id", query["_order_by"]);
        Assert.Equal(("1", "100"), (query["_page"], query["_per_page"]));
    }

    [Fact]
    public async Task Rule_016_1_an_empty_search_without_staff_categories_sends_no_query()
    {
        using var host = new KohaTestHost(api: Answer(() => Patrons("[]", "0")));

        await SearchAsync(host, "", [], PatronOrder.NewestFirst, Page(1, 20));

        Assert.False(Query(Assert.Single(host.Api.Requests).Uri).ContainsKey("q"));
    }

    [Fact]
    public async Task Rule_006_2_matches_every_name_word_and_takes_percent_underscore_and_backslash_literally()
    {
        using var host = new KohaTestHost(api: Answer(() => Patrons("[]", "0")));

        await SearchAsync(host, @"tan 5%_\", []);

        var query = JsonNode.Parse(Query(Assert.Single(host.Api.Requests).Uri)["q"])!;
        var ways = query["-or"]!.AsArray();
        Assert.Null(query["me.category_id"]);
        Assert.Equal(3, ways.Count);
        Assert.Equal(@"%tan 5\%\_\\%", ways[1]!["me.phone"]!["-like"]!.GetValue<string>());
        var words = ways[2]!["-and"]!.AsArray();
        Assert.Equal(
            ["%tan%", @"%5\%\_\\%"],
            words.Select(word => word!["-or"]![1]!["me.surname"]!["-like"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Rule_006_2_2_matches_the_ic_without_the_spaces_and_hyphens_of_the_text_and_the_mobile_with_them()
    {
        using var host = new KohaTestHost(api: Answer(() => Patrons("[]", "0")));

        await SearchAsync(host, "900101-01 1234", []);

        var ways = JsonNode.Parse(Query(Assert.Single(host.Api.Requests).Uri)["q"])!["-or"]!.AsArray();
        Assert.Equal("900101011234", ways[0]!["extended_attributes.attribute"]!.GetValue<string>());
        Assert.Equal("%900101-01 1234%", ways[1]!["me.phone"]!["-like"]!.GetValue<string>());
    }

    [Fact]
    public async Task Rule_006_2_2_leaves_out_the_ic_when_the_text_is_only_spaces_and_hyphens()
    {
        using var host = new KohaTestHost(api: Answer(() => Patrons("[]", "0")));

        await SearchAsync(host, "- -", []);

        var ways = JsonNode.Parse(Query(Assert.Single(host.Api.Requests).Uri)["q"])!["-or"]!.AsArray();
        Assert.Equal(2, ways.Count);
        Assert.Equal("%- -%", ways[0]!["me.phone"]!["-like"]!.GetValue<string>());
        Assert.NotNull(ways[1]!["-and"]);
    }

    [Fact]
    public async Task Brief_030_rule_4_reads_the_balance_and_the_termination_of_each_patron_for_the_status()
    {
        const string Patron = """
            [{ "patron_id": 51, "category_id": "M3", "expired": false, "account_balance": 12.5,
               "extended_attributes": [ { "type": "TERMINATED", "value": "2027-02-01 rules" } ] },
             { "patron_id": 52, "category_id": "M3", "expired": false, "account_balance": -2,
               "extended_attributes": [ { "type": "DEFERRED", "value": "153" } ] }]
            """;
        using var host = new KohaTestHost(api: Answer(() => Patrons(Patron, "2")));

        var result = await SearchAsync(host, "tan", []);

        Assert.Equal([(true, 12.5m), (false, -2m)], result.Patrons!.Select(patron => (patron.Terminated, patron.Balance)));
    }

    [Fact]
    public async Task Rule_016_returns_the_total_of_koha_and_each_patron_with_gender_date_enrolled_and_note_in_the_order_of_the_answer()
    {
        using var host = new KohaTestHost(api: Answer(() => Patrons($"[{FullPatron},{EmptyPatron}]", "75")));

        var result = await SearchAsync(host, "tan", []);

        Assert.True(result.IsListed);
        Assert.Equal(75, result.Total);
        Assert.Equal(
            [
                new FoundPatron("51", "219", "Mei Ling", "Tan", "陈美玲", "900101011234", "012-345 6789", "M3", PatronGender.Female, "2026-12-05", "2027-12-04", Expired: false, "Pays in cash"),
                new FoundPatron("52", null, null, null, null, null, null, "OLD", null, null, null, Expired: true, null),
            ],
            result.Patrons);
    }

    public static TheoryData<string, Func<HttpResponseMessage>, ListOutcome> KohaAnswers => new()
    {
        { "401 twice", () => KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Invalid token"}""", KohaResponses.Utf8WithoutHyphen), ListOutcome.AuthenticationFailed },
        { "403", () => KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"Forbidden"}""", KohaResponses.Utf8WithoutHyphen), ListOutcome.AuthenticationFailed },
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error_code":"internal_server_error"}"""), ListOutcome.Unavailable },
        { "503", () => KohaResponses.Json(HttpStatusCode.ServiceUnavailable, """{"error":"Under maintenance"}"""), ListOutcome.Unavailable },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error_code":"invalid_query"}"""), ListOutcome.InvalidResponse },
        { "200 not JSON", () => KohaResponses.Json(HttpStatusCode.OK, "<html></html>", "text/html"), ListOutcome.InvalidResponse },
        { "200 object", () => Patrons("{}", "0"), ListOutcome.InvalidResponse },
        { "200 no total", () => Patrons("[]"), ListOutcome.InvalidResponse },
        { "200 total not a number", () => Patrons("[]", "many"), ListOutcome.InvalidResponse },
        { "200 total twice", () => Patrons("[]", "1", "1"), ListOutcome.InvalidResponse },
        { "200 total below the patrons", () => Patrons($"[{FullPatron}]", "0"), ListOutcome.InvalidResponse },
        { "200 patron_id missing", () => Patrons("""[{"category_id":"M3","expired":false}]""", "1"), ListOutcome.InvalidResponse },
        { "200 category_id missing", () => Patrons("""[{"patron_id":51,"expired":false}]""", "1"), ListOutcome.InvalidResponse },
        { "200 expired missing", () => Patrons("""[{"patron_id":51,"category_id":"M3"}]""", "1"), ListOutcome.InvalidResponse },
        { "200 unpaired surrogate", () => Patrons("""[{"patron_id":51,"category_id":"M3","expired":false,"account_balance":0,"surname":"\ud800"}]""", "1"), ListOutcome.InvalidResponse },
        { "200 account_balance missing", () => Patrons("""[{"patron_id":51,"category_id":"M3","expired":false}]""", "1"), ListOutcome.InvalidResponse },
        { "200 account_balance text", () => Patrons("""[{"patron_id":51,"category_id":"M3","expired":false,"account_balance":"5"}]""", "1"), ListOutcome.InvalidResponse },
    };

    [Theory]
    [MemberData(nameof(KohaAnswers))]
    public async Task Rule_016_7_and_006_7_translate_each_failure_answer_of_koha(string name, Func<HttpResponseMessage> answer, ListOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var result = await SearchAsync(host, "tan", []);

        Assert.True(expected == result.Outcome, $"{name}: expected {expected}, got {result.Outcome}.");
        Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task Rule_006_7_reports_a_connection_failure_as_unavailable()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        var result = await SearchAsync(host, "tan", []);

        Assert.Equal(ListOutcome.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task Rule_006_7_reports_the_deadline_expiring_as_unavailable()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return Patrons("[]", "0");
        });

        var pending = host.Resolve<ISearchPatronsGateway>().SearchPatronsAsync(Search("tan"), [], PatronOrder.ByName, Page(1, 20), CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var result = await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
        Assert.Equal(ListOutcome.Unavailable, result.Outcome);
    }

    /// <summary>
    /// The search text and the record hold the marker <c>Zqx06</c>, which a log line cannot hold by chance. The URL of
    /// the request holds the search text; every component's log is read, at every level, and the HTTP client's own log
    /// lines, which name the path, show that the log of the request is captured.
    /// </summary>
    [Fact]
    public async Task Logs_neither_the_search_text_nor_a_field_of_a_patron_on_success_or_failure()
    {
        const string Patron = """
            [{ "patron_id": 51, "cardnumber": "88123456789012", "firstname": "FirstZqx06", "surname": "LastZqx06",
               "other_name": "ChineseZqx06", "phone": "PhoneZqx06", "category_id": "M3", "expired": false,
               "staff_notes": "NoteZqx06", "date_enrolled": "1999-01-02", "account_balance": 0,
               "extended_attributes": [ { "type": "IC", "value": "ICZqx06" } ] }]
            """;
        using var found = new KohaTestHost(api: Answer(() => Patrons(Patron, "1")));
        using var failed = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.InternalServerError, "{}")));

        Assert.True((await SearchAsync(found, "SearchZqx06", ["S1"])).IsListed);
        Assert.Equal(ListOutcome.Unavailable, (await SearchAsync(failed, "SearchZqx06", ["S1"])).Outcome);

        var text = string.Join('\n', found.Logs.Entries.Concat(failed.Logs.Entries).Select(entry => entry.AllText));
        Assert.Contains("/api/v1/patrons", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Zqx06", text, StringComparison.Ordinal);
        Assert.DoesNotContain("88123456789012", text, StringComparison.Ordinal);
        Assert.DoesNotContain("1999-01-02", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Rules_025_1_to_3_join_every_filled_field_with_and_beside_the_excluded_staff_categories()
    {
        using var host = new KohaTestHost(api: Answer(() => Patrons($"[{FullPatron}]", "1")));
        var search = Advanced(new PatronAdvancedSearchRequest
        {
            CardNumber = "0219",
            FirstName = "mei ling",
            LastName = "Tan",
            ChineseName = "美玲",
            Ic = "9001 1234",
            Mobile = "345",
            Email = "tan@",
            AddressLine1 = "Jalan 5%",
            AddressLine2 = "Taman",
            City = "Ipoh",
            State = "Perak",
            Postcode = "301",
            Country = "Malaysia",
            Note = "cash",
            PatronTypeId = "FREE",
            Gender = "male",
            DateEnrolledFrom = "2026-01-01",
            DateEnrolledTo = "2026-12-31",
            ExpiryDateTo = "2027-06-30",
        });

        var result = await host.Resolve<ISearchPatronsGateway>()
            .SearchPatronsAsync(search, ["S1"], PatronOrder.ByName, Page(2, 10), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

        Assert.Equal((1, "51"), (result.Total, Assert.Single(result.Patrons!).Id));
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal("/api/v1/patrons", request.Uri.AbsolutePath);
        Assert.Equal(["extended_attributes,account_balance"], request.Headers.GetValues("x-koha-embed"));
        var query = Query(request.Uri);
        Assert.Equal(("2", "10", "+me.surname,+me.firstname,+me.patron_id"), (query["_page"], query["_per_page"], query["_order_by"]));
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""
                    {
                      "-and": [
                        { "me.cardnumber": "219" },
                        { "me.firstname": { "-like": "%mei%" } },
                        { "me.firstname": { "-like": "%ling%" } },
                        { "me.surname": { "-like": "%Tan%" } },
                        { "me.other_name": { "-like": "%美玲%" } },
                        { "extended_attributes.code": "IC", "extended_attributes.attribute": { "-like": "%9001%" } },
                        { "extended_attributes.code": "IC", "extended_attributes.attribute": { "-like": "%1234%" } },
                        { "me.phone": { "-like": "%345%" } },
                        { "me.email": { "-like": "%tan@%" } },
                        { "me.address": { "-like": "%Jalan%" } },
                        { "me.address": { "-like": "%5\\%%" } },
                        { "me.address2": { "-like": "%Taman%" } },
                        { "me.city": { "-like": "%Ipoh%" } },
                        { "me.state": { "-like": "%Perak%" } },
                        { "me.postal_code": { "-like": "%301%" } },
                        { "me.country": { "-like": "%Malaysia%" } },
                        { "me.staff_notes": { "-like": "%cash%" } },
                        { "me.category_id": "FREE" },
                        { "me.gender": "M" },
                        { "me.date_enrolled": { ">=": "2026-01-01", "<=": "2026-12-31" } },
                        { "me.expiry_date": { "<=": "2027-06-30" } }
                      ],
                      "me.category_id": { "-not_in": [ "S1" ] }
                    }
                    """),
                JsonNode.Parse(query["q"])),
            query["q"]);
    }

    [Theory]
    [InlineData("female", "F")]
    [InlineData("male", "M")]
    public async Task Rule_025_1_sends_the_gender_as_kohas_letter(string gender, string letter)
    {
        using var host = new KohaTestHost(api: Answer(() => Patrons("[]", "0")));

        await host.Resolve<ISearchPatronsGateway>()
            .SearchPatronsAsync(Advanced(new PatronAdvancedSearchRequest { Gender = gender }), [], PatronOrder.ByName, Page(1, 20), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

        var query = JsonNode.Parse(Query(Assert.Single(host.Api.Requests).Uri)["q"])!;
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse($$"""{ "-and": [ { "me.gender": "{{letter}}" } ] }"""), query), query.ToJsonString());
    }

    [Fact]
    public async Task An_advanced_search_translates_a_failure_of_koha_and_logs_no_search_value()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.ServiceUnavailable, "{}")));

        var result = await host.Resolve<ISearchPatronsGateway>()
            .SearchPatronsAsync(Advanced(new PatronAdvancedSearchRequest { AddressLine1 = "StreetZqx06" }), [], PatronOrder.ByName, Page(1, 20), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

        Assert.Equal(ListOutcome.Unavailable, result.Outcome);
        var text = string.Join('\n', host.Logs.Entries.Select(entry => entry.AllText));
        Assert.Contains("/api/v1/patrons", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Zqx06", text, StringComparison.Ordinal);
    }

    private static PatronAdvancedSearch Advanced(PatronAdvancedSearchRequest request) =>
        PatronAdvancedSearch.TryCreate(request, out var search) is null ? search! : throw new ArgumentException("Not a valid search.", nameof(request));

    private static HttpResponseMessage Patrons(string json, params string?[] totals)
    {
        var response = KohaResponses.Json(HttpStatusCode.OK, json);
        foreach (var total in totals.OfType<string>())
        {
            response.Headers.Add("X-Total-Count", total);
        }

        return response;
    }

    private static ListPage Page(int number, int size) =>
        ListPage.TryCreate(number, size, out var page) ? page : throw new ArgumentOutOfRangeException(nameof(number));

    private static Dictionary<string, string> Query(Uri uri) =>
        uri.Query.TrimStart('?').Split('&').Select(pair => pair.Split('=', 2)).ToDictionary(
            pair => pair[0],
            pair => Uri.UnescapeDataString(pair[1]),
            StringComparer.Ordinal);

    private static PatronSearch Search(string text) =>
        PatronSearch.TryCreate(text, out var search) ? search : throw new ArgumentException("Not a valid search.", nameof(text));

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<SearchPatronsGatewayResult> SearchAsync(
        KohaTestHost host,
        string text,
        string[] excluded,
        PatronOrder order = PatronOrder.ByName,
        ListPage? page = null) =>
        host.Resolve<ISearchPatronsGateway>()
            .SearchPatronsAsync(Search(text), excluded, order, page ?? Page(1, 50), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
