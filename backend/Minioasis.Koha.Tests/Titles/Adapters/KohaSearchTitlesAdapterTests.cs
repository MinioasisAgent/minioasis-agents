using Microsoft.Extensions.Logging;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Requests;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Koha.Tests.Titles.Adapters;

/// <summary><c>searchTitles</c>'s read of Koha's titles, briefs 010 and 027, part 3.</summary>
public sealed class KohaSearchTitlesAdapterTests
{
    /// <summary>Two entries shaped as the test Koha (26.11) returned them to <c>listBiblio</c> with <c>x-koha-embed: items</c> on 2026-12-10, shortened.</summary>
    private const string Biblios = """
        [
          {"abstract":null,"author":"羅智成","biblio_id":352,"copyright_date":null,"creation_date":"2026-12-10","isbn":"9789570812345","item_type":"BK","items":[{"item_id":7,"external_id":"B1","checkouts_count":3,"last_checkout_date":"2026-11-02"},{"item_id":8,"external_id":"B2","checkouts_count":null,"last_checkout_date":null}],"publisher":"聯經","serial":false,"timestamp":"2026-12-10T00:17:21+08:00","title":"光之書"},
          {"abstract":null,"author":"","biblio_id":90,"creation_date":null,"isbn":null,"item_type":null,"items":[],"serial":false,"title":null}
        ]
        """;

    [Fact]
    public async Task Rules_3_and_4_ask_for_the_page_newest_first_as_json_with_the_items()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, "[]")));

        await SearchAsync(host, "", Page(3, 25));

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/biblios?_page=3&_per_page=25&_order_by=-biblio_id"), request.Uri);
        Assert.Equal("application/json", Assert.Single(request.Headers.Accept).MediaType);
        Assert.Equal(["items"], request.Headers.GetValues("x-koha-embed"));
        Assert.Null(request.Body);
    }

    [Fact]
    public async Task Rule_1_every_word_must_be_in_the_title_the_author_or_the_isbn_without_its_hyphens()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, "[]")));

        await SearchAsync(host, " Prince  978-0-15 ", Page(1, 20));

        var query = Query(Assert.Single(host.Api.Requests).Uri);
        Assert.Equal(("1", "20", "-biblio_id"), (query["_page"], query["_per_page"], query["_order_by"]));
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""
                    { "-and": [
                      { "-or": [ { "title": { "-like": "%Prince%" } }, { "author": { "-like": "%Prince%" } }, { "isbn": { "-like": "%Prince%" } } ] },
                      { "-or": [ { "title": { "-like": "%978-0-15%" } }, { "author": { "-like": "%978-0-15%" } }, { "isbn": { "-like": "%978015%" } } ] }
                    ] }
                    """),
                JsonNode.Parse(query["q"])),
            query["q"]);
    }

    [Fact]
    public async Task Rule_1_takes_percent_underscore_and_backslash_literally()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, "[]")));

        await SearchAsync(host, @"5%_\", Page(1, 20));

        var word = JsonNode.Parse(Query(Assert.Single(host.Api.Requests).Uri)["q"])!["-and"]![0]!["-or"]!;
        Assert.Equal(@"%5\%\_\\%", word[0]!["title"]!["-like"]!.GetValue<string>());
        Assert.Equal(@"%5\%\_\\%", word[2]!["isbn"]!["-like"]!.GetValue<string>());
    }

    [Fact]
    public async Task Rule_5_and_rules_027_2_and_4_return_each_title_with_its_material_type_code_copies_and_timestamp()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, Biblios, KohaResponses.Utf8WithoutHyphen)));

        var result = await SearchAsync(host, "", Page(1, 20));

        Assert.True(result.IsListed);
        Assert.Equal(2, result.Entries.Count);
        var first = result.Entries[0];
        Assert.Equal((Title(352), "光之書", "羅智成", "9789570812345", "BK"), (first.Id, first.Title, first.Author, first.Isbn, first.MaterialTypeCode));
        Assert.Equal([new CheckoutSummary(3, new DateOnly(2026, 11, 2)), new CheckoutSummary(0, null)], first.Copies);
        Assert.Equal(new DateTimeOffset(2026, 12, 10, 0, 17, 21, TimeSpan.FromHours(8)), first.LastModified);
        Assert.Equal(TimeSpan.FromHours(8), first.LastModified!.Value.Offset);
        var second = result.Entries[1];
        Assert.Equal((Title(90), null, null, null, null, null), (second.Id, second.Title, second.Author, second.Isbn, second.MaterialTypeCode, second.LastModified));
        Assert.Empty(second.Copies);
    }

    public static TheoryData<string, Func<HttpResponseMessage>, ListOutcome> KohaAnswers => new()
    {
        { "401 twice", () => KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Invalid token"}""", KohaResponses.Utf8WithoutHyphen), ListOutcome.AuthenticationFailed },
        { "403", () => KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"Forbidden"}""", KohaResponses.Utf8WithoutHyphen), ListOutcome.AuthenticationFailed },
        { "429", () => KohaResponses.Status(HttpStatusCode.TooManyRequests), ListOutcome.Unavailable },
        { "500", () => KohaResponses.Status(HttpStatusCode.InternalServerError), ListOutcome.Unavailable },
        { "503", () => KohaResponses.Json(HttpStatusCode.ServiceUnavailable, """{"error":"Under maintenance"}"""), ListOutcome.Unavailable },
        { "cut off", () => KohaResponses.CutOff(HttpStatusCode.OK, "[{"), ListOutcome.Unavailable },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"Invalid query"}"""), ListOutcome.InvalidResponse },
        { "414", () => KohaResponses.Json(HttpStatusCode.RequestUriTooLong, "<html></html>", "text/html"), ListOutcome.InvalidResponse },
        { "200 object", () => KohaResponses.Json(HttpStatusCode.OK, "{}"), ListOutcome.InvalidResponse },
        { "200 not JSON", () => KohaResponses.Json(HttpStatusCode.OK, "<html></html>", "text/html"), ListOutcome.InvalidResponse },
        { "200 null entry", () => KohaResponses.Json(HttpStatusCode.OK, "[null]"), ListOutcome.InvalidResponse },
        { "without biblio_id", () => KohaResponses.Json(HttpStatusCode.OK, """[{"title":"T","items":[]}]"""), ListOutcome.InvalidResponse },
        { "biblio_id 0", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":0,"items":[]}]"""), ListOutcome.InvalidResponse },
        { "biblio_id text", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":"5","items":[]}]"""), ListOutcome.InvalidResponse },
        { "without items", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":5}]"""), ListOutcome.InvalidResponse },
        { "items null", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":5,"items":null}]"""), ListOutcome.InvalidResponse },
        { "title a number", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":5,"items":[],"title":5}]"""), ListOutcome.InvalidResponse },
        { "item_type a number", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":5,"items":[],"item_type":5}]"""), ListOutcome.InvalidResponse },
        { "timestamp without offset", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":5,"items":[],"timestamp":"2026-12-10T08:00:00"}]"""), ListOutcome.InvalidResponse },
        { "timestamp a number", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":5,"items":[],"timestamp":5}]"""), ListOutcome.InvalidResponse },
        { "item not an object", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":5,"items":[7]}]"""), ListOutcome.InvalidResponse },
        { "checkouts_count negative", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":5,"items":[{"item_id":7,"checkouts_count":-1}]}]"""), ListOutcome.InvalidResponse },
        { "checkouts_count text", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":5,"items":[{"item_id":7,"checkouts_count":"2"}]}]"""), ListOutcome.InvalidResponse },
        { "last_checkout_date not a date", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":5,"items":[{"item_id":7,"last_checkout_date":"2026-12-10T08:00:00"}]}]"""), ListOutcome.InvalidResponse },
        { "author an unpaired surrogate", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":5,"items":[],"author":"\ud800"}]"""), ListOutcome.InvalidResponse },
        { "isbn invalid UTF-8", () => KohaResponses.JsonWithInvalidUtf8(HttpStatusCode.OK, """[{"biblio_id":5,"items":[],"isbn":"97#"}]""", "#"), ListOutcome.InvalidResponse },
    };

    [Theory]
    [MemberData(nameof(KohaAnswers))]
    public async Task Translates_each_failure_answer_of_koha_as_brief_001_does(string name, Func<HttpResponseMessage> answer, ListOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var result = await SearchAsync(host, "prince", Page(1, 20));

        Assert.True(expected == result.Outcome, $"{name}: expected {expected}, got {result.Outcome}.");
        Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task A_connection_failure_is_unavailable()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        Assert.Equal(ListOutcome.Unavailable, (await SearchAsync(host, "", Page(1, 20))).Outcome);
    }

    [Fact]
    public async Task The_deadline_expiring_is_unavailable()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaResponses.Json(HttpStatusCode.OK, "[]");
        });

        var pending = host.Resolve<ISearchTitlesGateway>().SearchTitlesAsync(Search(""), Page(1, 20), CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var result = await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
        Assert.Equal(ListOutcome.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task No_token_is_an_authentication_failure()
    {
        using var host = new KohaTestHost(oauth: (_, _) => Task.FromResult(
            KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"access_denied"}""", KohaResponses.Utf8WithoutHyphen)));

        Assert.Equal(ListOutcome.AuthenticationFailed, (await SearchAsync(host, "", Page(1, 20))).Outcome);
        Assert.Empty(host.Api.Requests);
    }

    [Fact]
    public async Task Rules_025_1_and_2_join_every_filled_field_of_the_title_with_and_in_one_read()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, Biblios, KohaResponses.Utf8WithoutHyphen)));
        var search = Advanced(new TitleAdvancedSearchRequest
        {
            Title = "little prince",
            Author = "Saint",
            Isbn = "978-0",
            Publisher = "50%",
            MaterialTypeId = "BK",
            DateAddedFrom = "2026-12-01",
        }).WithListEntries([new TitleListCondition(TitleListField.Publisher, [12, 5])]);

        var result = await AdvancedSearchAsync(host, search, Page(2, 20));

        Assert.True(result.IsListed);
        Assert.Equal([352, 90], result.Entries.Select(title => title.Id.Value));
        Assert.Equal(2, result.Entries[0].Copies.Count);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(["items"], request.Headers.GetValues("x-koha-embed"));
        var query = Query(request.Uri);
        Assert.Equal(("2", "20", "-biblio_id"), (query["_page"], query["_per_page"], query["_order_by"]));
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""
                    { "-and": [
                      { "title": { "-like": "%little%" } },
                      { "title": { "-like": "%prince%" } },
                      { "author": { "-like": "%Saint%" } },
                      { "isbn": { "-like": "%9780%" } },
                      { "publisher": { "-in": ["12", "5"] } },
                      { "item_type": "BK" },
                      { "creation_date": { ">=": "2026-12-01" } }
                    ] }
                    """),
                JsonNode.Parse(query["q"])),
            query["q"]);
    }

    [Fact]
    public async Task Rule_025_5_with_a_copy_field_reads_the_titles_of_the_page_again_by_number_with_every_copy()
    {
        const string Matching = """
            [ {"biblio_id":352,"items":[{"item_id":8,"external_id":"B2"}]},
              {"biblio_id":90,"items":[{"item_id":3,"external_id":"B21"}]} ]
            """;
        using var host = new KohaTestHost(api: (request, _) => Task.FromResult(
            request.RequestUri!.Query.Contains("-in", StringComparison.Ordinal)
                ? KohaResponses.Json(HttpStatusCode.OK, Biblios, KohaResponses.Utf8WithoutHyphen)
                : KohaResponses.Json(HttpStatusCode.OK, Matching)));
        var search = Advanced(new TitleAdvancedSearchRequest
        {
            Title = "light",
            CopyBarcode = "b2",
            CopyShelfMark = "823 SAI",
            CopySource = "Gift",
            CopyStatus = "checked_out",
        }).WithListEntries([new TitleListCondition(TitleListField.CopySource, [8])]);

        var result = await AdvancedSearchAsync(host, search, Page(3, 2));

        Assert.True(result.IsListed);
        Assert.Equal([352, 90], result.Entries.Select(title => title.Id.Value));
        Assert.Equal([2, 0], result.Entries.Select(title => title.Copies.Count));
        Assert.Equal(2, host.Api.Requests.Count);
        var first = Query(host.Api.Requests[0].Uri);
        Assert.Equal(("3", "2"), (first["_page"], first["_per_page"]));
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""
                    { "-and": [
                      { "title": { "-like": "%light%" } },
                      { "items.external_id": { "-like": "%b2%" } },
                      { "items.callnumber": { "-like": "%823%" } },
                      { "items.callnumber": { "-like": "%SAI%" } },
                      { "items.acquisition_source": { "-in": ["8"] } },
                      { "items.checked_out_date": { "!=": null } }
                    ] }
                    """),
                JsonNode.Parse(first["q"])),
            first["q"]);
        var second = Query(host.Api.Requests[1].Uri);
        Assert.Equal(("1", "2", "-biblio_id"), (second["_page"], second["_per_page"], second["_order_by"]));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{ "biblio_id": { "-in": [352, 90] } }"""), JsonNode.Parse(second["q"])), second["q"]);
        Assert.Equal(["items"], host.Api.Requests[1].Headers.GetValues("x-koha-embed"));
    }

    [Theory]
    [InlineData("checked_out", """{ "items.checked_out_date": { "!=": null } }""")]
    [InlineData("lost", """{ "items.lost_status": { "!=": 0 } }""")]
    [InlineData("withdrawn", """{ "items.withdrawn": { "!=": 0 } }""")]
    [InlineData("damaged", """{ "items.damaged_status": { "!=": 0 } }""")]
    [InlineData("not_for_loan", """{ "items.not_for_loan_status": { "!=": 0 } }""")]
    public async Task Rule_025_6_maps_each_copy_status_to_its_field_of_the_copy(string status, string condition)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, "[]")));

        await AdvancedSearchAsync(host, Advanced(new TitleAdvancedSearchRequest { CopyStatus = status }), Page(1, 20));

        var query = JsonNode.Parse(Query(Assert.Single(host.Api.Requests).Uri)["q"])!;
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(condition), query["-and"]![0]), query.ToJsonString());
    }

    [Fact]
    public async Task Rule_025_5_reads_nothing_more_when_no_title_meets_the_copy_fields()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, "[]")));

        var result = await AdvancedSearchAsync(host, Advanced(new TitleAdvancedSearchRequest { CopyBarcode = "none" }), Page(1, 20));

        Assert.True(result.IsListed);
        Assert.Empty(result.Entries);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Brief_032_rule_6_finds_a_series_by_its_entry_numbers_and_a_tag_with_one_regexp_on_collection_title()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, Biblios, KohaResponses.Utf8WithoutHyphen)));
        var search = Advanced(new TitleAdvancedSearchRequest { Series = "詩叢", Tag = "poetry" })
            .WithListEntries(
            [
                new TitleListCondition(TitleListField.Series, [31]),
                new TitleListCondition(TitleListField.Tag, [41, 4, 410]),
            ]);

        var result = await AdvancedSearchAsync(host, search, Page(1, 20));

        Assert.True(result.IsListed);
        var query = Query(Assert.Single(host.Api.Requests).Uri);
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""
                    { "-and": [
                      { "series_title": { "-in": ["31"] } },
                      { "collection_title": { "-regexp": "(^| [|] )(41|4|410)( [|] |$)" } }
                    ] }
                    """),
                JsonNode.Parse(query["q"])),
            query["q"]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Rule_025_5_a_failure_of_either_read_is_the_outcome(int failingRead)
    {
        var reads = 0;
        using var host = new KohaTestHost(api: (_, _) => Task.FromResult(
            Interlocked.Increment(ref reads) == failingRead
                ? KohaResponses.Json(HttpStatusCode.ServiceUnavailable, "{}")
                : KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":352,"items":[]}]""")));

        var result = await AdvancedSearchAsync(host, Advanced(new TitleAdvancedSearchRequest { CopySource = "Gift" })
            .WithListEntries([new TitleListCondition(TitleListField.CopySource, [8])]), Page(1, 20));

        Assert.Equal(ListOutcome.Unavailable, result.Outcome);
        Assert.Equal(failingRead, host.Api.Requests.Count);
        Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
    }

    private static TitleAdvancedSearch Advanced(TitleAdvancedSearchRequest request) =>
        TitleAdvancedSearch.TryCreate(request, out var search) is null ? search! : throw new ArgumentException("Not a valid search.", nameof(request));

    private static Task<ListGatewayResult<FoundTitle>> AdvancedSearchAsync(KohaTestHost host, TitleAdvancedSearch search, ListPage page) =>
        host.Resolve<ISearchTitlesGateway>()
            .SearchTitlesAsync(search, page, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static TitleId Title(int id) =>
        TitleId.TryCreate(id, out var titleId) ? titleId : throw new ArgumentOutOfRangeException(nameof(id));

    private static ListPage Page(int number, int size) =>
        ListPage.TryCreate(number, size, out var page) ? page : throw new ArgumentOutOfRangeException(nameof(number));

    private static TitleSearch Search(string text) =>
        TitleSearch.TryCreate(text, out var search) ? search : throw new ArgumentException("Not a valid search.", nameof(text));

    private static Dictionary<string, string> Query(Uri uri) =>
        uri.Query.TrimStart('?').Split('&').Select(pair => pair.Split('=', 2)).ToDictionary(
            pair => pair[0],
            pair => Uri.UnescapeDataString(pair[1]),
            StringComparer.Ordinal);

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(
        Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<ListGatewayResult<FoundTitle>> SearchAsync(KohaTestHost host, string text, ListPage page) =>
        host.Resolve<ISearchTitlesGateway>()
            .SearchTitlesAsync(Search(text), page, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
