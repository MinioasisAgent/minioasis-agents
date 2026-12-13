using Microsoft.Extensions.Logging;
using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Results;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;
using static Minioasis.Koha.Tests.CatalogueLists.TestDoubles.KohaVendors;

namespace Minioasis.Koha.Tests.CatalogueLists.Adapters;

public sealed class KohaListVendorsAdapterTests
{
    [Fact]
    public async Task Rule_1_asks_for_one_page_of_the_lists_type_with_every_word_in_the_name_in_order_of_the_name()
    {
        using var host = new KohaTestHost(api: Answer(() => Page("0")));

        await SearchAsync(host, CatalogueList.Publishers, "sun 100%_press", 3, 25);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("/api/v1/acquisitions/vendors", request.Uri.AbsolutePath);
        var query = System.Web.HttpUtility.ParseQueryString(request.Uri.Query);
        Assert.Equal(("3", "25", "name"), (query["_page"], query["_per_page"], query["_order_by"]));
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""
                    {"-and":[{"type":"Publisher"},{"name":{"-like":"%sun%"}},{"name":{"-like":"%100\\%\\_press%"}}]}
                    """),
                JsonNode.Parse(query["q"]!)),
            query["q"]);
    }

    [Fact]
    public async Task Rule_1_an_empty_search_asks_only_for_the_lists_type()
    {
        using var host = new KohaTestHost(api: Answer(() => Page("0")));

        await SearchAsync(host, CatalogueList.Sources, "", 1, 20);

        var query = System.Web.HttpUtility.ParseQueryString(Assert.Single(host.Api.Requests).Uri.Query);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{"-and":[{"type":"Source"}]}"""), JsonNode.Parse(query["q"]!)), query["q"]);
    }

    [Fact]
    public async Task Rule_1_reads_each_entry_and_the_total_from_x_total_count()
    {
        using var host = new KohaTestHost(api: Answer(() => Page("42", Vendor(12, "Sunrise Press", "Publisher"), Vendor(7, "聯經", "Publisher"))));

        var result = await SearchAsync(host, CatalogueList.Publishers, "", 1, 2);

        Assert.True(result.IsListed);
        Assert.Equal(42, result.Total);
        Assert.Equal([new CatalogueEntry(12, "Sunrise Press"), new CatalogueEntry(7, "聯經")], result.Entries);
    }

    public static TheoryData<string, Func<HttpResponseMessage>> InvalidAnswers => new()
    {
        { "no total", () => Page(null, Vendor(12, "A", "Publisher")) },
        { "a total that is not a number", () => Page("many", Vendor(12, "A", "Publisher")) },
        { "a total below the entries", () => Page("0", Vendor(12, "A", "Publisher")) },
        { "not an array", () => KohaResponses.Json(HttpStatusCode.OK, "{}") },
        { "an entry without a number", () => Page("1", new JsonObject { ["name"] = "A" }) },
        { "an entry with number 0", () => Page("1", Vendor(0, "A", "Publisher")) },
        { "an entry without a name", () => Page("1", new JsonObject { ["id"] = 12, ["name"] = null }) },
        { "not JSON", () => KohaResponses.Json(HttpStatusCode.OK, "<html></html>", "text/html") },
    };

    [Theory]
    [MemberData(nameof(InvalidAnswers))]
    public async Task An_answer_that_cannot_be_used_is_an_invalid_response(string name, Func<HttpResponseMessage> answer)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var result = await SearchAsync(host, CatalogueList.Publishers, "", 1, 20);

        Assert.True(result.Outcome == ListOutcome.InvalidResponse, $"{name}: got {result.Outcome}.");
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, ListOutcome.Unavailable)]
    [InlineData(HttpStatusCode.TooManyRequests, ListOutcome.Unavailable)]
    [InlineData(HttpStatusCode.Forbidden, ListOutcome.AuthenticationFailed)]
    [InlineData(HttpStatusCode.BadRequest, ListOutcome.InvalidResponse)]
    public async Task Each_failed_answer_is_translated_as_in_brief_001_and_logged_without_the_url(HttpStatusCode status, ListOutcome outcome)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"Something went wrong"}""")));

        var result = await SearchAsync(host, CatalogueList.Publishers, "secret words", 1, 20);

        Assert.Equal(outcome, result.Outcome);
        var logged = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Equal((int)status, logged.Values["KohaStatus"]);
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.AllText.Contains("secret", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_connection_failure_is_unavailable()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        Assert.Equal(ListOutcome.Unavailable, (await SearchAsync(host, CatalogueList.Sources, "", 1, 20)).Outcome);
    }

    [Fact]
    public async Task Rules_3_and_5_the_read_for_a_name_asks_for_the_lists_type_and_the_exact_name()
    {
        using var host = new KohaTestHost(api: Answer(() => Page("1", Vendor(8, "Book Fair", "Source"))));

        var result = await FindAsync(host, CatalogueList.Sources, "book fair");

        Assert.Equal([new CatalogueEntry(8, "Book Fair")], result.Entries);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal("/api/v1/acquisitions/vendors", request.Uri.AbsolutePath);
        var query = System.Web.HttpUtility.ParseQueryString(request.Uri.Query);
        Assert.Equal("100", query["_per_page"]);
        Assert.True(
            JsonNode.DeepEquals(JsonNode.Parse("""{"-and":[{"type":"Source"},{"name":"book fair"}]}"""), JsonNode.Parse(query["q"]!)),
            query["q"]);
    }

    [Fact]
    public async Task The_read_for_a_name_needs_no_total()
    {
        using var host = new KohaTestHost(api: Answer(() => Page(null)));

        var result = await FindAsync(host, CatalogueList.Publishers, "Sunrise Press");

        Assert.True(result.IsListed);
        Assert.Empty(result.Entries);
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, ListOutcome.Unavailable)]
    [InlineData(HttpStatusCode.Unauthorized, ListOutcome.AuthenticationFailed)]
    [InlineData(HttpStatusCode.NotFound, ListOutcome.InvalidResponse)]
    public async Task The_read_for_a_name_translates_each_failed_answer_as_in_brief_001(HttpStatusCode status, ListOutcome outcome)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"x"}""")));

        Assert.Equal(outcome, (await FindAsync(host, CatalogueList.Publishers, "Sunrise Press")).Outcome);
    }

    [Theory]
    [InlineData(CatalogueList.Series, "Series")]
    [InlineData(CatalogueList.Tags, "Tag")]
    public async Task Brief_032_decision_2_a_series_and_a_tag_are_vendors_of_their_own_type(CatalogueList list, string type)
    {
        using var host = new KohaTestHost(api: Answer(() => Page("0")));

        await SearchAsync(host, list, "", 1, 20);

        var query = System.Web.HttpUtility.ParseQueryString(Assert.Single(host.Api.Requests).Uri.Query);
        Assert.True(
            JsonNode.DeepEquals(JsonNode.Parse($$"""{"-and":[{"type":"{{type}}"}]}"""), JsonNode.Parse(query["q"]!)),
            query["q"]);
    }

    [Fact]
    public async Task Brief_032_rule_3_reads_every_number_in_one_request_and_gives_each_vendor_its_list()
    {
        using var host = new KohaTestHost(api: Answer(() => Page(
            null,
            Vendor(12, "聯經", "Publisher"),
            Vendor(31, "現代詩叢", "Series"),
            Vendor(41, "Poetry", "tag"),
            Vendor(8, "Book Fair", "Source"),
            Vendor(50, "A bookseller", null))));

        var result = await ReadAsync(host, "12", "31", "41", "8", "50");

        Assert.True(result.IsListed);
        Assert.Equal(
            [
                new CatalogueEntryOfList(12, "聯經", CatalogueList.Publishers),
                new CatalogueEntryOfList(31, "現代詩叢", CatalogueList.Series),
                new CatalogueEntryOfList(41, "Poetry", CatalogueList.Tags),
                new CatalogueEntryOfList(8, "Book Fair", CatalogueList.Sources),
                new CatalogueEntryOfList(50, "A bookseller", null),
            ],
            result.Entries);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal("/api/v1/acquisitions/vendors", request.Uri.AbsolutePath);
        var query = System.Web.HttpUtility.ParseQueryString(request.Uri.Query);
        Assert.Equal("5", query["_per_page"]);
        Assert.True(
            JsonNode.DeepEquals(JsonNode.Parse("""{"-and":[{"id":{"-in":[12,31,41,8,50]}}]}"""), JsonNode.Parse(query["q"]!)),
            query["q"]);
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, ListOutcome.Unavailable)]
    [InlineData(HttpStatusCode.Unauthorized, ListOutcome.AuthenticationFailed)]
    [InlineData(HttpStatusCode.BadRequest, ListOutcome.InvalidResponse)]
    public async Task Brief_032_the_read_by_number_translates_each_failed_answer_as_in_brief_001(HttpStatusCode status, ListOutcome outcome)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"x"}""")));

        Assert.Equal(outcome, (await ReadAsync(host, "12")).Outcome);
    }

    [Fact]
    public async Task Brief_032_the_read_by_number_fails_as_unavailable_without_a_connection()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        Assert.Equal(ListOutcome.Unavailable, (await ReadAsync(host, "12")).Outcome);
    }

    private static Task<ListGatewayResult<CatalogueEntryOfList>> ReadAsync(KohaTestHost host, params string[] numbers) =>
        host.Resolve<IReadCatalogueEntriesGateway>()
            .ReadCatalogueEntriesAsync([.. numbers.Select(Id)], TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static Task<SearchCatalogueListGatewayResult> SearchAsync(
        KohaTestHost host,
        CatalogueList list,
        string text,
        int number,
        int size) =>
        host.Resolve<ISearchCatalogueListGateway>()
            .SearchCatalogueListAsync(
                list,
                CatalogueSearch.TryCreate(text, out var search) ? search : throw new ArgumentOutOfRangeException(nameof(text)),
                ListPage.TryCreate(number, size, out var page) ? page : throw new ArgumentOutOfRangeException(nameof(number)),
                TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static Task<ListGatewayResult<CatalogueEntry>> FindAsync(KohaTestHost host, CatalogueList list, string name) =>
        host.Resolve<IFindCatalogueEntryGateway>()
            .FindCatalogueEntriesAsync(list, name, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
