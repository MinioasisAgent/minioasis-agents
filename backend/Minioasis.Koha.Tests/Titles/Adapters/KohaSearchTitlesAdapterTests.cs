using Microsoft.Extensions.Logging;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Requests;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Koha.Tests.Titles.Adapters;

/// <summary><c>searchTitles</c>'s read of Koha's titles and <c>countTitles</c>'s reads of single positions, briefs 010 and 027, part 3.</summary>
public sealed class KohaSearchTitlesAdapterTests
{
    /// <summary>Two entries shaped as the test Koha (26.11) returned them to <c>listBiblio</c> with <c>x-koha-embed: items</c> on 2026-12-10, shortened.</summary>
    private const string Biblios = """
        [
          {"abstract":null,"author":"羅智成","biblio_id":352,"copyright_date":null,"creation_date":"2026-12-10","isbn":"9789570812345","item_type":"BK","items":[{"item_id":7,"external_id":"B1","checked_out_date":null,"lost_status":0,"withdrawn":0,"effective_not_for_loan_status":0,"checkouts_count":3,"last_checkout_date":"2026-11-02"},{"item_id":8,"external_id":"B2","checked_out_date":"2026-12-05","lost_status":1,"withdrawn":2,"effective_not_for_loan_status":-1,"checkouts_count":null,"last_checkout_date":null}],"publisher":"聯經","serial":false,"timestamp":"2026-12-10T00:17:21+08:00","title":"光之書"},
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
    public async Task Rule_1_brief_041_rule_1_and_brief_048_rule_5_every_word_must_be_in_the_title_the_author_the_isbn_without_hyphens_the_issn_or_a_barcode_as_typed()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, "[]")));

        await SearchAsync(host, " Prince  978-0-15 03764583 ", Page(1, 20));

        var query = Query(Assert.Single(host.Api.Requests).Uri);
        Assert.Equal(("1", "20", "-biblio_id"), (query["_page"], query["_per_page"], query["_order_by"]));
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""
                    { "-and": [
                      { "-or": [
                        { "title": { "-like": "%Prince%" } }, { "author": { "-like": "%Prince%" } },
                        { "isbn": { "-like": "%Prince%" } }, { "issn": { "-like": "%Prince%" } },
                        { "items.external_id": { "-like": "%Prince%" } } ] },
                      { "-or": [
                        { "title": { "-like": "%978-0-15%" } }, { "author": { "-like": "%978-0-15%" } },
                        { "isbn": { "-like": "%978015%" } }, { "issn": { "-like": "%978-0-15%" } },
                        { "items.external_id": { "-like": "%978-0-15%" } } ] },
                      { "-or": [
                        { "title": { "-like": "%03764583%" } }, { "author": { "-like": "%03764583%" } },
                        { "isbn": { "-like": "%03764583%" } }, { "issn": { "-like": "%0376-4583%" } },
                        { "items.external_id": { "-like": "%03764583%" } } ] }
                    ] }
                    """),
                JsonNode.Parse(query["q"])),
            query["q"]);
    }

    [Fact]
    public async Task Brief_050_decision_5_a_word_that_names_a_language_adds_no_language_condition_to_the_simple_search()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, "[]")));

        await SearchAsync(host, "malay CHINESE", Page(1, 20));

        var query = Query(Assert.Single(host.Api.Requests).Uri);
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""
                    { "-and": [
                      { "-or": [
                        { "title": { "-like": "%malay%" } }, { "author": { "-like": "%malay%" } },
                        { "isbn": { "-like": "%malay%" } }, { "issn": { "-like": "%malay%" } },
                        { "items.external_id": { "-like": "%malay%" } } ] },
                      { "-or": [
                        { "title": { "-like": "%CHINESE%" } }, { "author": { "-like": "%CHINESE%" } },
                        { "isbn": { "-like": "%CHINESE%" } }, { "issn": { "-like": "%CHINESE%" } },
                        { "items.external_id": { "-like": "%CHINESE%" } } ] }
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
        Assert.Equal(@"%5\%\_\\%", word[3]!["issn"]!["-like"]!.GetValue<string>());
        Assert.Equal(@"%5\%\_\\%", word[4]!["items.external_id"]!["-like"]!.GetValue<string>());
    }

    [Fact]
    public async Task Brief_041_rule_2_with_text_reads_the_titles_of_the_page_again_by_number_with_every_copy()
    {
        const string Matching = """
            [ {"biblio_id":352,"items":[{"item_id":8,"external_id":"B2","lost_status":0,"withdrawn":0,"effective_not_for_loan_status":0}]},
              {"biblio_id":90,"items":[]} ]
            """;
        using var host = new KohaTestHost(api: (request, _) => Task.FromResult(
            request.RequestUri!.Query.Contains("-in", StringComparison.Ordinal)
                ? KohaResponses.Json(HttpStatusCode.OK, Biblios, KohaResponses.Utf8WithoutHyphen)
                : KohaResponses.Json(HttpStatusCode.OK, Matching)));

        var result = await SearchAsync(host, "b2", Page(3, 2));

        Assert.Equal([352, 90], result.Select(title => title.Id.Value));
        Assert.Equal([2, 0], result.Select(title => title.Copies.Count));
        Assert.Equal(2, host.Api.Requests.Count);
        var first = Query(host.Api.Requests[0].Uri);
        Assert.Equal(("3", "2"), (first["_page"], first["_per_page"]));
        Assert.Contains("items.external_id", first["q"], StringComparison.Ordinal);
        var second = Query(host.Api.Requests[1].Uri);
        Assert.Equal(("1", "2", "-biblio_id"), (second["_page"], second["_per_page"], second["_order_by"]));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{ "biblio_id": { "-in": [352, 90] } }"""), JsonNode.Parse(second["q"])), second["q"]);
        Assert.Equal(["items"], host.Api.Requests[1].Headers.GetValues("x-koha-embed"));
    }

    [Fact]
    public async Task Brief_041_rule_2_reads_once_when_the_text_is_empty()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, Biblios, KohaResponses.Utf8WithoutHyphen)));

        var result = await SearchAsync(host, "   ", Page(1, 2));

        Assert.Equal([352, 90], result.Select(title => title.Id.Value));
        Assert.DoesNotContain("q", Query(Assert.Single(host.Api.Requests).Uri).Keys);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Brief_041_rule_2_a_failure_of_either_read_is_the_failure(int failingRead)
    {
        var reads = 0;
        using var host = new KohaTestHost(api: (_, _) => Task.FromResult(
            Interlocked.Increment(ref reads) == failingRead
                ? KohaResponses.Json(HttpStatusCode.ServiceUnavailable, "{}")
                : KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":352,"items":[]}]""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => SearchAsync(host, "MOT0012", Page(1, 20)));

        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
        Assert.Equal(failingRead, host.Api.Requests.Count);
        Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task Rules_5_and_7_and_rules_027_2_and_4_return_each_title_with_its_material_type_code_copies_and_timestamp()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, Biblios, KohaResponses.Utf8WithoutHyphen)));

        var result = await SearchAsync(host, "", Page(1, 20));

        Assert.Equal(2, result.Count);
        var first = result[0];
        Assert.Equal((Title(352), "光之書", "羅智成", "9789570812345", "BK"), (first.Id, first.Title, first.Author, first.Isbn, first.MaterialTypeCode));
        Assert.Equal(
            [
                new FoundCopy(new TitleCopy(Item(7), 0, 0, 0, CheckedOut: false, "B1"), new CheckoutSummary(3, new DateOnly(2026, 11, 2))),
                new FoundCopy(new TitleCopy(Item(8), 1, 2, -1, CheckedOut: true, "B2"), new CheckoutSummary(0, null)),
            ],
            first.Copies);
        Assert.Equal(new DateTimeOffset(2026, 12, 10, 0, 17, 21, TimeSpan.FromHours(8)), first.LastModified);
        Assert.Equal(TimeSpan.FromHours(8), first.LastModified!.Value.Offset);
        var second = result[1];
        Assert.Equal((Title(90), null, null, null, null, null), (second.Id, second.Title, second.Author, second.Isbn, second.MaterialTypeCode, second.LastModified));
        Assert.Empty(second.Copies);
    }

    /// <summary>The answers that the adapter cannot use: one status of the shared translation, and each answer that only this adapter judges.</summary>
    public static TheoryData<string, Func<HttpResponseMessage>, string> FailedAnswers => new()
    {
        { "500", () => KohaResponses.Status(HttpStatusCode.InternalServerError), "koha.unavailable" },
        { "503", () => KohaResponses.Json(HttpStatusCode.ServiceUnavailable, """{"error":"Under maintenance"}"""), "koha.unavailable" },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"Invalid query"}"""), "koha.invalid_response" },
        { "414", () => KohaResponses.Json(HttpStatusCode.RequestUriTooLong, "<html></html>", "text/html"), "koha.invalid_response" },
        { "200 object", () => KohaResponses.Json(HttpStatusCode.OK, "{}"), "koha.invalid_response" },
        { "200 not JSON", () => KohaResponses.Json(HttpStatusCode.OK, "<html></html>", "text/html"), "koha.invalid_response" },
        { "200 null entry", () => KohaResponses.Json(HttpStatusCode.OK, "[null]"), "koha.invalid_response" },
        { "without biblio_id", () => KohaResponses.Json(HttpStatusCode.OK, """[{"title":"T","items":[]}]"""), "koha.invalid_response" },
        { "biblio_id 0", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":0,"items":[]}]"""), "koha.invalid_response" },
        { "biblio_id text", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":"5","items":[]}]"""), "koha.invalid_response" },
        { "without items", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":5}]"""), "koha.invalid_response" },
        { "items null", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":5,"items":null}]"""), "koha.invalid_response" },
        { "title a number", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":5,"items":[],"title":5}]"""), "koha.invalid_response" },
        { "item_type a number", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":5,"items":[],"item_type":5}]"""), "koha.invalid_response" },
        { "timestamp without offset", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":5,"items":[],"timestamp":"2026-12-10T08:00:00"}]"""), "koha.invalid_response" },
        { "timestamp a number", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":5,"items":[],"timestamp":5}]"""), "koha.invalid_response" },
        { "item not an object", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":5,"items":[7]}]"""), "koha.invalid_response" },
        { "item without lost_status", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":5,"items":[{"item_id":7,"withdrawn":0,"effective_not_for_loan_status":0}]}]"""), "koha.invalid_response" },
        { "checkouts_count negative", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":5,"items":[{"item_id":7,"lost_status":0,"withdrawn":0,"effective_not_for_loan_status":0,"checkouts_count":-1}]}]"""), "koha.invalid_response" },
        { "checkouts_count text", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":5,"items":[{"item_id":7,"lost_status":0,"withdrawn":0,"effective_not_for_loan_status":0,"checkouts_count":"2"}]}]"""), "koha.invalid_response" },
        { "last_checkout_date not a date", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":5,"items":[{"item_id":7,"lost_status":0,"withdrawn":0,"effective_not_for_loan_status":0,"last_checkout_date":"2026-12-10T08:00:00"}]}]"""), "koha.invalid_response" },
    };

    [Theory]
    [MemberData(nameof(FailedAnswers))]
    public async Task Translates_each_failure_answer_of_koha_as_brief_001_does(
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => SearchAsync(host, "prince", Page(1, 20)));

        Assert.True(code == failure.Failure.Code, $"{name}: expected {code}, got {failure.Failure.Code}.");
        Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task Rules_025_1_and_2_and_048_5_join_every_filled_field_of_the_title_with_and_in_one_read()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, Biblios, KohaResponses.Utf8WithoutHyphen)));
        var search = Advanced(new TitleAdvancedSearchRequest
        {
            Title = "little prince",
            Author = "Saint",
            Isbn = "978-0",
            Issn = "0376458x 458",
            Publisher = "50%",
            MaterialTypeId = "BK",
            DateAddedFrom = "2026-12-01",
        }).WithListEntries([new TitleListCondition(TitleListField.Publisher, [12, 5])]);

        var result = await AdvancedSearchAsync(host, search, Page(2, 20));

        Assert.Equal([352, 90], result.Select(title => title.Id.Value));
        Assert.Equal(2, result[0].Copies.Count);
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
                      { "issn": { "-like": "%0376-458X%" } },
                      { "issn": { "-like": "%458%" } },
                      { "publisher": { "-in": ["12", "5"] } },
                      { "item_type": "BK" },
                      { "creation_date": { ">=": "2026-12-01" } }
                    ] }
                    """),
                JsonNode.Parse(query["q"])),
            query["q"]);
    }

    [Fact]
    public async Task Brief_050_rule_4_a_language_is_one_like_condition_on_collection_volume_and_reads_once()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, Biblios, KohaResponses.Utf8WithoutHyphen)));

        await AdvancedSearchAsync(host, Advanced(new TitleAdvancedSearchRequest { LanguageId = "may", MaterialTypeId = "BK" }), Page(1, 20));

        var query = Query(Assert.Single(host.Api.Requests).Uri);
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""
                    { "-and": [ { "collection_volume": { "-like": "%may%" } }, { "item_type": "BK" } ] }
                    """),
                JsonNode.Parse(query["q"])),
            query["q"]);
    }

    [Fact]
    public async Task Rule_025_5_with_a_copy_field_reads_the_titles_of_the_page_again_by_number_with_every_copy()
    {
        const string Matching = """
            [ {"biblio_id":352,"items":[{"item_id":8,"external_id":"B2","lost_status":0,"withdrawn":0,"effective_not_for_loan_status":0}]},
              {"biblio_id":90,"items":[{"item_id":3,"external_id":"B21","lost_status":0,"withdrawn":0,"effective_not_for_loan_status":0}]} ]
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

        Assert.Equal([352, 90], result.Select(title => title.Id.Value));
        Assert.Equal([2, 0], result.Select(title => title.Copies.Count));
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

        Assert.Empty(result);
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
    public async Task Rule_025_5_a_failure_of_either_read_is_the_failure(int failingRead)
    {
        var reads = 0;
        using var host = new KohaTestHost(api: (_, _) => Task.FromResult(
            Interlocked.Increment(ref reads) == failingRead
                ? KohaResponses.Json(HttpStatusCode.ServiceUnavailable, "{}")
                : KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":352,"items":[]}]""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => AdvancedSearchAsync(host, Advanced(new TitleAdvancedSearchRequest { CopySource = "Gift" })
            .WithListEntries([new TitleListCondition(TitleListField.CopySource, [8])]), Page(1, 20)));

        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
        Assert.Equal(failingRead, host.Api.Requests.Count);
        Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
    }

    [Theory]
    [InlineData("[]", false)]
    [InlineData("""[{"biblio_id":5,"title":"T"}]""", true)]
    public async Task Rule_6_asks_for_one_title_at_the_position_newest_first_without_the_items_when_the_text_is_empty(
        string answer,
        bool held)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, answer)));

        var found = await HasTitleAtAsync(host, "  ", 4_096);

        Assert.Equal(held, found);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/biblios?_page=4096&_per_page=1&_order_by=-biblio_id"), request.Uri);
        Assert.Equal("application/json", Assert.Single(request.Headers.Accept).MediaType);
        Assert.False(request.Headers.Contains("x-koha-embed"));
    }

    /// <summary>
    /// Rule 6: the count asks with the query of <c>searchTitles</c>. A text is compared with the copies' barcodes, and the
    /// test Koha (26.11, 2026-12-27) answers 500 to a condition on <c>items.</c> without the embedded items, so the
    /// items are embedded for a text, as for an advanced search with a copy field, and only then.
    /// </summary>
    [Fact]
    public async Task Rule_6_asks_with_the_query_of_the_search_and_embeds_the_items_only_for_a_condition_on_a_copy()
    {
        var copyField = Advanced(new TitleAdvancedSearchRequest { Title = "prince", CopyShelfMark = "823" });
        var titleFields = Advanced(new TitleAdvancedSearchRequest { Title = "prince", MaterialTypeId = "BK", DateAddedFrom = "2026-12-01" });
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, "[]")));
        await SearchAsync(host, "prince 978-0", Page(1, 20));
        await AdvancedSearchAsync(host, copyField, Page(1, 20));
        await AdvancedSearchAsync(host, titleFields, Page(1, 20));
        var counts = host.Resolve<ICountTitlesGateway>();

        Assert.False(await counts.HasTitleAtAsync(Search("prince 978-0"), 64, TestContext.Current.CancellationToken));
        Assert.False(await counts.HasTitleAtAsync(copyField, 64, TestContext.Current.CancellationToken));
        Assert.False(await counts.HasTitleAtAsync(titleFields, 64, TestContext.Current.CancellationToken));

        var requests = host.Api.Requests.ToArray();
        var probes = requests[^3..];
        Assert.Equal(requests[..3].Select(request => Query(request.Uri)["q"]), probes.Select(request => Query(request.Uri)["q"]));
        Assert.All(probes, probe => Assert.Equal(("64", "1", "-biblio_id"), (Query(probe.Uri)["_page"], Query(probe.Uri)["_per_page"], Query(probe.Uri)["_order_by"])));
        Assert.Equal([true, true, false], probes.Select(probe => probe.Headers.Contains("x-koha-embed")));
        Assert.Equal(["items"], probes[0].Headers.GetValues("x-koha-embed"));
    }

    public static TheoryData<string, Func<HttpResponseMessage>, string> FailedCountAnswers => new()
    {
        { "500", () => KohaResponses.Status(HttpStatusCode.InternalServerError), "koha.unavailable" },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"Invalid query"}"""), "koha.invalid_response" },
        { "200 object", () => KohaResponses.Json(HttpStatusCode.OK, "{}"), "koha.invalid_response" },
        { "200 not JSON", () => KohaResponses.Json(HttpStatusCode.OK, "<html></html>", "text/html"), "koha.invalid_response" },
    };

    [Theory]
    [MemberData(nameof(FailedCountAnswers))]
    public async Task Rule_6_4_translates_each_failure_answer_of_koha_as_brief_001_does(
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => HasTitleAtAsync(host, "prince", 8));

        Assert.True(code == failure.Failure.Code, $"{name}: expected {code}, got {failure.Failure.Code}.");
        Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
    }

    private static Task<bool> HasTitleAtAsync(KohaTestHost host, string text, int position) =>
        host.Resolve<ICountTitlesGateway>()
            .HasTitleAtAsync(Search(text), position, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static TitleAdvancedSearch Advanced(TitleAdvancedSearchRequest request) =>
        TitleAdvancedSearch.TryCreate(request, out var search) is null ? search! : throw new ArgumentException("Not a valid search.", nameof(request));

    private static Task<IReadOnlyList<FoundTitle>> AdvancedSearchAsync(KohaTestHost host, TitleAdvancedSearch search, ListPage page) =>
        host.Resolve<ISearchTitlesGateway>()
            .SearchTitlesAsync(search, page, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static TitleId Title(int id) =>
        TitleId.TryCreate(id, out var titleId) ? titleId : throw new ArgumentOutOfRangeException(nameof(id));

    private static ItemId Item(int id) =>
        ItemId.TryCreate(id, out var itemId) ? itemId : throw new ArgumentOutOfRangeException(nameof(id));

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

    private static Task<IReadOnlyList<FoundTitle>> SearchAsync(KohaTestHost host, string text, ListPage page) =>
        host.Resolve<ISearchTitlesGateway>()
            .SearchTitlesAsync(Search(text), page, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
