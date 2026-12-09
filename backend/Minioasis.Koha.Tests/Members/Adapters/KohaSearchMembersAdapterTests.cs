using Microsoft.Extensions.Logging;
using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Results;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Koha.Tests.Members.Adapters;

public sealed class KohaSearchMembersAdapterTests
{
    private const string FullPatron = """
        {
          "patron_id": 51, "cardnumber": "219", "firstname": "Mei Ling", "surname": "Tan", "other_name": "陈美玲",
          "phone": "012-345 6789", "category_id": "M3", "expiry_date": "2027-12-04", "expired": false,
          "extended_attributes": [ { "type": "GRP", "value": "x" }, { "type": "IC", "value": "900101011234" } ]
        }
        """;

    private const string EmptyPatron = """{ "patron_id": 52, "cardnumber": "", "firstname": null, "category_id": "OLD", "expired": true }""";

    [Fact]
    public async Task Rule_006_2_sends_one_query_that_joins_the_four_ways_with_or_and_leaves_out_the_staff_categories()
    {
        using var host = new KohaTestHost(api: Answer(() => Patrons("[]", "0")));

        await SearchAsync(host, " 0219 ", ["S1", "S2"]);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("/api/v1/patrons", request.Uri.AbsolutePath);
        Assert.Equal(["extended_attributes"], request.Headers.GetValues("x-koha-embed"));
        Assert.Null(request.Body);
        var query = Query(request.Uri);
        Assert.Equal("50", query["_per_page"]);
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
    public async Task Rule_006_4_returns_the_total_of_koha_and_each_member_in_the_order_of_the_answer()
    {
        using var host = new KohaTestHost(api: Answer(() => Patrons($"[{FullPatron},{EmptyPatron}]", "75")));

        var result = await SearchAsync(host, "tan", []);

        Assert.True(result.IsListed);
        Assert.Equal(75, result.Total);
        Assert.Equal(
            [
                new FoundMember("51", "219", "Mei Ling", "Tan", "陈美玲", "900101011234", "012-345 6789", "M3", "2027-12-04", Expired: false),
                new FoundMember("52", null, null, null, null, null, null, "OLD", null, Expired: true),
            ],
            result.Members);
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
        { "200 no total", () => Patrons("[]", null), ListOutcome.InvalidResponse },
        { "200 total below the members", () => Patrons($"[{FullPatron}]", "0"), ListOutcome.InvalidResponse },
        { "200 patron_id missing", () => Patrons("""[{"category_id":"M3","expired":false}]""", "1"), ListOutcome.InvalidResponse },
        { "200 category_id missing", () => Patrons("""[{"patron_id":51,"expired":false}]""", "1"), ListOutcome.InvalidResponse },
        { "200 expired missing", () => Patrons("""[{"patron_id":51,"category_id":"M3"}]""", "1"), ListOutcome.InvalidResponse },
        { "200 unpaired surrogate", () => Patrons("""[{"patron_id":51,"category_id":"M3","expired":false,"surname":"\ud800"}]""", "1"), ListOutcome.InvalidResponse },
    };

    [Theory]
    [MemberData(nameof(KohaAnswers))]
    public async Task Rule_006_7_translates_each_failure_answer_of_koha(string name, Func<HttpResponseMessage> answer, ListOutcome expected)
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

        var pending = host.Resolve<ISearchMembersGateway>().SearchMembersAsync(Search("tan"), [], 50, CancellationToken.None);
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
    public async Task Logs_neither_the_search_text_nor_a_field_of_a_member_on_success_or_failure()
    {
        const string Patron = """
            [{ "patron_id": 51, "cardnumber": "88123456789012", "firstname": "FirstZqx06", "surname": "LastZqx06",
               "other_name": "ChineseZqx06", "phone": "PhoneZqx06", "category_id": "M3", "expired": false,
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
    }

    private static HttpResponseMessage Patrons(string json, string? total)
    {
        var response = KohaResponses.Json(HttpStatusCode.OK, json);
        if (total is not null)
        {
            response.Headers.Add("X-Total-Count", total);
        }

        return response;
    }

    private static Dictionary<string, string> Query(Uri uri) =>
        uri.Query.TrimStart('?').Split('&').Select(pair => pair.Split('=', 2)).ToDictionary(
            pair => pair[0],
            pair => Uri.UnescapeDataString(pair[1]),
            StringComparer.Ordinal);

    private static MemberSearch Search(string text) =>
        MemberSearch.TryCreate(text, out var search) ? search : throw new ArgumentException("Not a valid search.", nameof(text));

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<SearchMembersGatewayResult> SearchAsync(KohaTestHost host, string text, string[] excluded) =>
        host.Resolve<ISearchMembersGateway>()
            .SearchMembersAsync(Search(text), excluded, 50, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
