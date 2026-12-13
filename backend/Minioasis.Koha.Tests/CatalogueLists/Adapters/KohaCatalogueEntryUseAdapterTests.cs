using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Outcomes;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;
using static Minioasis.Koha.Tests.CatalogueLists.TestDoubles.KohaVendors;

namespace Minioasis.Koha.Tests.CatalogueLists.Adapters;

public sealed class KohaCatalogueEntryUseAdapterTests
{
    public static TheoryData<CatalogueList, string, string> Reads => new()
    {
        { CatalogueList.Publishers, "biblios", """{ "publisher": "12" }""" },
        { CatalogueList.Series, "biblios", """{ "series_title": "12" }""" },
        { CatalogueList.Tags, "biblios", """{ "collection_title": { "-regexp": "(^| [|] )(12)( [|] |$)" } }""" },
        { CatalogueList.Sources, "items", """{ "acquisition_source": "12" }""" },
    };

    [Theory]
    [MemberData(nameof(Reads))]
    public async Task Brief_033_rule_3_reads_one_record_that_holds_the_number_in_the_place_of_the_list(
        CatalogueList list,
        string path,
        string query)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, "[]")));

        var outcome = await FindUseAsync(host, list, "12");

        Assert.Equal(CatalogueEntryUseOutcome.Unused, outcome);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal($"/api/v1/{path}", request.Uri.AbsolutePath);
        Assert.Contains("application/json", request.Headers.Accept.Select(accept => accept.MediaType));
        var parameters = Parameters(request.Uri);
        Assert.Equal("1", parameters["_per_page"]);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(query), JsonNode.Parse(parameters["q"])), parameters["q"]);
        Assert.Equal(2, parameters.Count);
    }

    [Theory]
    [InlineData(CatalogueList.Publishers)]
    [InlineData(CatalogueList.Sources)]
    public async Task Brief_033_rule_3_one_record_in_the_answer_means_that_the_entry_is_used(CatalogueList list)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":352,"item_id":7}]""")));

        Assert.Equal(CatalogueEntryUseOutcome.Used, await FindUseAsync(host, list, "12"));
    }

    public static TheoryData<string, Func<HttpResponseMessage>, CatalogueEntryUseOutcome> Failures => new()
    {
        { "401", () => KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Invalid token"}"""), CatalogueEntryUseOutcome.AuthenticationFailed },
        { "403", () => KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"Forbidden"}"""), CatalogueEntryUseOutcome.AuthenticationFailed },
        { "429", () => KohaResponses.Status(HttpStatusCode.TooManyRequests), CatalogueEntryUseOutcome.Unavailable },
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"x"}"""), CatalogueEntryUseOutcome.Unavailable },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"x"}"""), CatalogueEntryUseOutcome.InvalidResponse },
        { "404", NotFound, CatalogueEntryUseOutcome.InvalidResponse },
        { "200 with an object", () => KohaResponses.Json(HttpStatusCode.OK, "{}"), CatalogueEntryUseOutcome.InvalidResponse },
        { "200 that is not JSON", () => KohaResponses.Json(HttpStatusCode.OK, "<html></html>", "text/html"), CatalogueEntryUseOutcome.InvalidResponse },
        { "cut off", () => KohaResponses.CutOff(HttpStatusCode.OK, "[{"), CatalogueEntryUseOutcome.Unavailable },
    };

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task Translates_each_failure_as_in_brief_001(
        string name,
        Func<HttpResponseMessage> answer,
        CatalogueEntryUseOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var outcome = await FindUseAsync(host, CatalogueList.Series, "12");

        Assert.True(expected == outcome, $"{name}: expected {expected}, got {outcome}.");
    }

    [Fact]
    public async Task A_connection_failure_is_unavailable()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        Assert.Equal(CatalogueEntryUseOutcome.Unavailable, await FindUseAsync(host, CatalogueList.Tags, "12"));
    }

    private static Dictionary<string, string> Parameters(Uri uri) =>
        uri.Query.TrimStart('?').Split('&').Select(pair => pair.Split('=', 2)).ToDictionary(
            pair => pair[0],
            pair => Uri.UnescapeDataString(pair[1]),
            StringComparer.Ordinal);

    private static Task<CatalogueEntryUseOutcome> FindUseAsync(KohaTestHost host, CatalogueList list, string id) =>
        host.Resolve<IFindCatalogueEntryUseGateway>()
            .FindCatalogueEntryUseAsync(list, Id(id), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
