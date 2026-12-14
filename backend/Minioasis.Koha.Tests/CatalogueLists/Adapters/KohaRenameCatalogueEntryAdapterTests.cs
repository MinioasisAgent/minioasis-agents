using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Outcomes;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;
using static Minioasis.Koha.Tests.CatalogueLists.TestDoubles.KohaVendors;

namespace Minioasis.Koha.Tests.CatalogueLists.Adapters;

public sealed class KohaRenameCatalogueEntryAdapterTests
{
    [Fact]
    public async Task Brief_033_decision_1_sends_one_put_to_the_vendor_with_the_name_only()
    {
        using var host = new KohaTestHost(api: Answer(() => One(Vendor(12, "現代詩叢", "Series"))));

        var outcome = await RenameAsync(host, "12", "現代詩叢");

        Assert.Equal(RenameCatalogueEntryOutcome.Renamed, outcome);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/acquisitions/vendors/12"), request.Uri);
        Assert.Equal("application/json", request.MediaType);
        var body = JsonNode.Parse(request.Body!);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{ "name": "現代詩叢" }"""), body), body?.ToJsonString());
    }

    public static TheoryData<string, Func<HttpResponseMessage>, RenameCatalogueEntryOutcome> Answers => new()
    {
        { "404", NotFound, RenameCatalogueEntryOutcome.NotFound },
        { "404 without a body", () => KohaResponses.Status(HttpStatusCode.NotFound), RenameCatalogueEntryOutcome.NotFound },
        { "401", () => KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Invalid token"}"""), RenameCatalogueEntryOutcome.AuthenticationFailed },
        { "403", () => KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"Forbidden"}"""), RenameCatalogueEntryOutcome.AuthenticationFailed },
        { "429", () => KohaResponses.Status(HttpStatusCode.TooManyRequests), RenameCatalogueEntryOutcome.Unavailable },
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"x"}"""), RenameCatalogueEntryOutcome.Unavailable },
        { "503", () => KohaResponses.Status(HttpStatusCode.ServiceUnavailable), RenameCatalogueEntryOutcome.Unavailable },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"errors":[{"message":"x","path":"/body/name"}]}"""), RenameCatalogueEntryOutcome.InvalidResponse },
        { "204", () => KohaResponses.Status(HttpStatusCode.NoContent), RenameCatalogueEntryOutcome.InvalidResponse },
        { "redirect", () => KohaResponses.Redirect(), RenameCatalogueEntryOutcome.InvalidResponse },
    };

    [Theory]
    [MemberData(nameof(Answers))]
    public async Task Rule_4_translates_each_answer_and_sends_the_write_once(
        string name,
        Func<HttpResponseMessage> answer,
        RenameCatalogueEntryOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var outcome = await RenameAsync(host, "12", "A");

        Assert.True(expected == outcome, $"{name}: expected {expected}, got {outcome}.");
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_4_a_connection_failure_is_unavailable_and_the_write_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        Assert.Equal(RenameCatalogueEntryOutcome.Unavailable, await RenameAsync(host, "12", "A"));
        Assert.Single(host.Api.Requests);
    }

    private static Task<RenameCatalogueEntryOutcome> RenameAsync(KohaTestHost host, string id, string name) =>
        host.Resolve<IRenameCatalogueEntryGateway>()
            .RenameCatalogueEntryAsync(Id(id), name, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
