using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.Shared.Errors;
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

        Assert.True(await RenameAsync(host, "12", "現代詩叢"));
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/acquisitions/vendors/12"), request.Uri);
        Assert.Equal("application/json", request.MediaType);
        var body = JsonNode.Parse(request.Body!);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{ "name": "現代詩叢" }"""), body), body?.ToJsonString());
    }

    public static TheoryData<string, Func<HttpResponseMessage>> NotFoundAnswers => new()
    {
        { "404", NotFound },
        { "404 without a body", () => KohaResponses.Status(HttpStatusCode.NotFound) },
    };

    /// <summary>The answers that the adapter cannot use: one status of the shared translation, and each answer that only this adapter judges.</summary>
    public static TheoryData<string, Func<HttpResponseMessage>, string> FailedAnswers => new()
    {
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"x"}"""), "koha.unavailable" },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"errors":[{"message":"x","path":"/body/name"}]}"""), "koha.invalid_response" },
    };

    [Theory]
    [MemberData(nameof(NotFoundAnswers))]
    public async Task Rule_4_a_404_is_no_such_entry_and_the_write_is_sent_once(string name, Func<HttpResponseMessage> answer)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        Assert.False(await RenameAsync(host, "12", "A"), name);
        Assert.Single(host.Api.Requests);
    }

    [Theory]
    [MemberData(nameof(FailedAnswers))]
    public async Task Rule_4_translates_each_failed_answer_and_sends_the_write_once(
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => RenameAsync(host, "12", "A"));

        Assert.True(code == failure.Failure.Code, $"{name}: expected {code}, got {failure.Failure.Code}.");
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_4_a_connection_failure_is_unavailable_and_the_write_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => RenameAsync(host, "12", "A"));

        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
        Assert.Single(host.Api.Requests);
    }

    private static Task<bool> RenameAsync(KohaTestHost host, string id, string name) =>
        host.Resolve<IRenameCatalogueEntryGateway>()
            .RenameCatalogueEntryAsync(Id(id), name, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
