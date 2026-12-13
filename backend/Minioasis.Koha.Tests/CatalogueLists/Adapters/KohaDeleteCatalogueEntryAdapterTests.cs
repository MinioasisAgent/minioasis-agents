using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Outcomes;
using Minioasis.Application.CatalogueLists.Results;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using Xunit;
using static Minioasis.Koha.Tests.CatalogueLists.TestDoubles.KohaVendors;

namespace Minioasis.Koha.Tests.CatalogueLists.Adapters;

public sealed class KohaDeleteCatalogueEntryAdapterTests
{
    [Theory]
    [InlineData("Publisher", CatalogueList.Publishers)]
    [InlineData("publisher", CatalogueList.Publishers)]
    [InlineData("Source", CatalogueList.Sources)]
    [InlineData("SOURCE", CatalogueList.Sources)]
    [InlineData("Series", CatalogueList.Series)]
    [InlineData("Tag", CatalogueList.Tags)]
    [InlineData("Bookseller", null)]
    [InlineData(null, null)]
    public async Task Rule_4_the_read_asks_for_the_vendor_and_returns_its_name_and_the_list_of_its_type(string? type, CatalogueList? list)
    {
        using var host = new KohaTestHost(api: Answer(() => One(Vendor(12, "現代詩叢", type))));

        var result = await ReadAsync(host, "12");

        Assert.Equal((ReadCatalogueEntryOutcome.Found, list, "現代詩叢"), (result.Outcome, result.List, result.Name));
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/acquisitions/vendors/12"), request.Uri);
    }

    public static TheoryData<string, Func<HttpResponseMessage>, ReadCatalogueEntryOutcome> ReadAnswers => new()
    {
        { "404 not_found", NotFound, ReadCatalogueEntryOutcome.NotFound },
        { "404 without a code", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Not found"}"""), ReadCatalogueEntryOutcome.InvalidResponse },
        { "403", () => KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"Forbidden"}"""), ReadCatalogueEntryOutcome.AuthenticationFailed },
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"x"}"""), ReadCatalogueEntryOutcome.Unavailable },
        { "200 with another vendor", () => One(Vendor(13, "A", "Publisher")), ReadCatalogueEntryOutcome.InvalidResponse },
        { "200 without a name", () => KohaResponses.Json(HttpStatusCode.OK, """{"id":12,"type":"Publisher"}"""), ReadCatalogueEntryOutcome.InvalidResponse },
        { "200 that is not JSON", () => KohaResponses.Json(HttpStatusCode.OK, "<html></html>", "text/html"), ReadCatalogueEntryOutcome.InvalidResponse },
    };

    [Theory]
    [MemberData(nameof(ReadAnswers))]
    public async Task Rule_4_the_read_translates_each_answer_as_in_brief_001(
        string name,
        Func<HttpResponseMessage> answer,
        ReadCatalogueEntryOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var outcome = (await ReadAsync(host, "12")).Outcome;

        Assert.True(expected == outcome, $"{name}: expected {expected}, got {outcome}.");
    }

    [Fact]
    public async Task Rule_7_the_delete_sends_one_delete_for_the_vendor()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Status(HttpStatusCode.NoContent)));

        var outcome = await DeleteAsync(host, "12");

        Assert.Equal(DeleteCatalogueEntryOutcome.Deleted, outcome);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Delete, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/acquisitions/vendors/12"), request.Uri);
    }

    public static TheoryData<string, Func<HttpResponseMessage>, DeleteCatalogueEntryOutcome> DeleteAnswers => new()
    {
        { "404", NotFound, DeleteCatalogueEntryOutcome.NotFound },
        { "404 without a body", () => KohaResponses.Status(HttpStatusCode.NotFound), DeleteCatalogueEntryOutcome.NotFound },
        { "401", () => KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Invalid token"}"""), DeleteCatalogueEntryOutcome.AuthenticationFailed },
        { "403", () => KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"Forbidden"}"""), DeleteCatalogueEntryOutcome.AuthenticationFailed },
        { "429", () => KohaResponses.Status(HttpStatusCode.TooManyRequests), DeleteCatalogueEntryOutcome.Unavailable },
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"x"}"""), DeleteCatalogueEntryOutcome.Unavailable },
        { "409", () => KohaResponses.Json(HttpStatusCode.Conflict, """{"error":"Vendor has baskets"}"""), DeleteCatalogueEntryOutcome.InvalidResponse },
        { "200", () => KohaResponses.Json(HttpStatusCode.OK, "{}"), DeleteCatalogueEntryOutcome.InvalidResponse },
    };

    [Theory]
    [MemberData(nameof(DeleteAnswers))]
    public async Task Rules_4_and_7_the_delete_translates_each_answer_and_is_sent_once(
        string name,
        Func<HttpResponseMessage> answer,
        DeleteCatalogueEntryOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var outcome = await DeleteAsync(host, "12");

        Assert.True(expected == outcome, $"{name}: expected {expected}, got {outcome}.");
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_7_a_connection_failure_during_the_delete_is_unavailable_and_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        Assert.Equal(DeleteCatalogueEntryOutcome.Unavailable, await DeleteAsync(host, "12"));
        Assert.Single(host.Api.Requests);
    }

    private static Task<ReadCatalogueEntryGatewayResult> ReadAsync(KohaTestHost host, string id) =>
        host.Resolve<IReadCatalogueEntryGateway>()
            .ReadCatalogueEntryAsync(Id(id), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static Task<DeleteCatalogueEntryOutcome> DeleteAsync(KohaTestHost host, string id) =>
        host.Resolve<IDeleteCatalogueEntryGateway>()
            .DeleteCatalogueEntryAsync(Id(id), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
