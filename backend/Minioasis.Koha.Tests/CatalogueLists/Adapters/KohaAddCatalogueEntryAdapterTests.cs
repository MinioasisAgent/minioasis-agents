using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Shared.Errors;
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

        Assert.Equal(12, await AddAsync(host, list, "誠品書店"));
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/acquisitions/vendors"), request.Uri);
        Assert.Equal("application/json", request.MediaType);
        var body = JsonNode.Parse(request.Body!);
        Assert.True(JsonNode.DeepEquals(new JsonObject { ["name"] = "誠品書店", ["type"] = type }, body), body?.ToJsonString());
    }

    /// <summary>The answers that the adapter cannot use: one status of the shared translation, and each answer that only this adapter judges.</summary>
    public static TheoryData<string, Func<HttpResponseMessage>, string> FailedAnswers => new()
    {
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"Something went wrong"}"""), "koha.unavailable" },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"errors":[{"message":"x","path":"/body/name"}]}"""), "koha.invalid_response" },
        { "200", () => One(Vendor(12, "A", "Publisher")), "koha.invalid_response" },
        { "201 with id 0", () => One(Vendor(0, "A", "Publisher"), HttpStatusCode.Created), "koha.invalid_response" },
        { "201 that is not JSON", () => KohaResponses.Json(HttpStatusCode.Created, "<html></html>", "text/html"), "koha.invalid_response" },
    };

    [Theory]
    [MemberData(nameof(FailedAnswers))]
    public async Task Rule_7_translates_each_failed_answer_of_koha_and_sends_the_write_once(
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => AddAsync(host, CatalogueList.Publishers, "A"));

        Assert.True(code == failure.Failure.Code, $"{name}: expected {code}, got {failure.Failure.Code}.");
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_7_a_connection_failure_is_unavailable_and_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => AddAsync(host, CatalogueList.Sources, "A"));

        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
        Assert.Single(host.Api.Requests);
    }

    private static Task<int> AddAsync(KohaTestHost host, CatalogueList list, string name) =>
        host.Resolve<IAddCatalogueEntryGateway>()
            .AddCatalogueEntryAsync(list, name, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
