using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Outcomes;
using Minioasis.Application.CatalogueLists.Results;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;
using static Minioasis.Koha.Tests.CatalogueLists.TestDoubles.KohaVendors;

namespace Minioasis.Koha.Tests.CatalogueLists.Adapters;

public sealed class KohaAddCatalogueEntryAdapterTests
{
    [Theory]
    [InlineData(CatalogueList.Publishers, "Publisher")]
    [InlineData(CatalogueList.Sources, "Source")]
    [InlineData(CatalogueList.Series, "Series")]
    [InlineData(CatalogueList.Tags, "Tag")]
    public async Task Sends_one_post_with_the_name_and_the_lists_type_only(CatalogueList list, string type)
    {
        using var host = new KohaTestHost(api: Answer(() => One(Vendor(12, "誠品書店", type), HttpStatusCode.Created)));

        var result = await AddAsync(host, list, "誠品書店");

        Assert.Equal((AddCatalogueEntryOutcome.Added, 12), (result.Outcome, result.EntryId));
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/acquisitions/vendors"), request.Uri);
        Assert.Equal("application/json", request.MediaType);
        var body = JsonNode.Parse(request.Body!);
        Assert.True(JsonNode.DeepEquals(new JsonObject { ["name"] = "誠品書店", ["type"] = type }, body), body?.ToJsonString());
    }

    public static TheoryData<string, Func<HttpResponseMessage>, AddCatalogueEntryOutcome> KohaAnswers => new()
    {
        { "401", () => KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Invalid token"}"""), AddCatalogueEntryOutcome.AuthenticationFailed },
        { "403", () => KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"Forbidden"}"""), AddCatalogueEntryOutcome.AuthenticationFailed },
        { "429", () => KohaResponses.Status(HttpStatusCode.TooManyRequests), AddCatalogueEntryOutcome.Unavailable },
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"Something went wrong"}"""), AddCatalogueEntryOutcome.Unavailable },
        { "503", () => KohaResponses.Status(HttpStatusCode.ServiceUnavailable), AddCatalogueEntryOutcome.Unavailable },
        { "cut off", () => KohaResponses.CutOff(HttpStatusCode.Created, """{"id":1"""), AddCatalogueEntryOutcome.Unavailable },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"errors":[{"message":"x","path":"/body/name"}]}"""), AddCatalogueEntryOutcome.InvalidResponse },
        { "200", () => One(Vendor(12, "A", "Publisher")), AddCatalogueEntryOutcome.InvalidResponse },
        { "201 with id 0", () => One(Vendor(0, "A", "Publisher"), HttpStatusCode.Created), AddCatalogueEntryOutcome.InvalidResponse },
        { "201 that is not JSON", () => KohaResponses.Json(HttpStatusCode.Created, "<html></html>", "text/html"), AddCatalogueEntryOutcome.InvalidResponse },
        { "301", () => KohaResponses.Redirect(), AddCatalogueEntryOutcome.InvalidResponse },
    };

    [Theory]
    [MemberData(nameof(KohaAnswers))]
    public async Task Rule_7_translates_each_answer_of_koha_and_sends_the_write_once(
        string name,
        Func<HttpResponseMessage> answer,
        AddCatalogueEntryOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var outcome = (await AddAsync(host, CatalogueList.Publishers, "A")).Outcome;

        Assert.True(expected == outcome, $"{name}: expected {expected}, got {outcome}.");
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_7_a_connection_failure_is_unavailable_and_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        Assert.Equal(AddCatalogueEntryOutcome.Unavailable, (await AddAsync(host, CatalogueList.Sources, "A")).Outcome);
        Assert.Single(host.Api.Requests);
    }

    private static Task<AddCatalogueEntryGatewayResult> AddAsync(KohaTestHost host, CatalogueList list, string name) =>
        host.Resolve<IAddCatalogueEntryGateway>()
            .AddCatalogueEntryAsync(list, name, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
