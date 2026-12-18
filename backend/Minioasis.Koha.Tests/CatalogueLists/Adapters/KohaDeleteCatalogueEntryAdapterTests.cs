using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Shared.Errors;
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

        var entry = await ReadAsync(host, "12");

        Assert.Equal((list, "現代詩叢"), (entry?.List, entry?.Name));
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/acquisitions/vendors/12"), request.Uri);
    }

    /// <summary>The answers that the adapter cannot use: one status of the shared translation, and each answer that only this adapter judges.</summary>
    public static TheoryData<string, Func<HttpResponseMessage>, string> ReadFailedAnswers => new()
    {
        { "404 without a code", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Not found"}"""), "koha.invalid_response" },
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"x"}"""), "koha.unavailable" },
        { "200 with another vendor", () => One(Vendor(13, "A", "Publisher")), "koha.invalid_response" },
        { "200 without a name", () => KohaResponses.Json(HttpStatusCode.OK, """{"id":12,"type":"Publisher"}"""), "koha.invalid_response" },
        { "200 that is not JSON", () => KohaResponses.Json(HttpStatusCode.OK, "<html></html>", "text/html"), "koha.invalid_response" },
    };

    [Fact]
    public async Task Rule_4_the_read_of_a_404_not_found_is_no_such_entry()
    {
        using var host = new KohaTestHost(api: Answer(NotFound));

        Assert.Null(await ReadAsync(host, "12"));
    }

    [Theory]
    [MemberData(nameof(ReadFailedAnswers))]
    public async Task Rule_4_the_read_translates_each_failed_answer_as_in_brief_001(
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => ReadAsync(host, "12"));

        Assert.True(code == failure.Failure.Code, $"{name}: expected {code}, got {failure.Failure.Code}.");
    }

    [Fact]
    public async Task Rule_7_the_delete_sends_one_delete_for_the_vendor()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Status(HttpStatusCode.NoContent)));

        Assert.True(await DeleteAsync(host, "12"));
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Delete, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/acquisitions/vendors/12"), request.Uri);
    }

    public static TheoryData<string, Func<HttpResponseMessage>> DeleteNotFoundAnswers => new()
    {
        { "404", NotFound },
        { "404 without a body", () => KohaResponses.Status(HttpStatusCode.NotFound) },
    };

    /// <summary>The answers that the adapter cannot use: one status of the shared translation, and each answer that only this adapter judges.</summary>
    public static TheoryData<string, Func<HttpResponseMessage>, string> DeleteFailedAnswers => new()
    {
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"x"}"""), "koha.unavailable" },
        { "409", () => KohaResponses.Json(HttpStatusCode.Conflict, """{"error":"Vendor has baskets"}"""), "koha.invalid_response" },
        { "200", () => KohaResponses.Json(HttpStatusCode.OK, "{}"), "koha.invalid_response" },
    };

    [Theory]
    [MemberData(nameof(DeleteNotFoundAnswers))]
    public async Task Rule_4_a_404_of_the_delete_is_no_such_entry_and_is_sent_once(string name, Func<HttpResponseMessage> answer)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        Assert.False(await DeleteAsync(host, "12"), name);
        Assert.Single(host.Api.Requests);
    }

    [Theory]
    [MemberData(nameof(DeleteFailedAnswers))]
    public async Task Rules_4_and_7_the_delete_translates_each_failed_answer_and_is_sent_once(
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => DeleteAsync(host, "12"));

        Assert.True(code == failure.Failure.Code, $"{name}: expected {code}, got {failure.Failure.Code}.");
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_7_a_connection_failure_during_the_delete_is_unavailable_and_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        await Assert.ThrowsAsync<KohaFailedException>(() => DeleteAsync(host, "12"));
        Assert.Single(host.Api.Requests);
    }

    private static Task<CatalogueEntryOfList?> ReadAsync(KohaTestHost host, string id) =>
        host.Resolve<IReadCatalogueEntryGateway>()
            .ReadCatalogueEntryAsync(Id(id), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static Task<bool> DeleteAsync(KohaTestHost host, string id) =>
        host.Resolve<IDeleteCatalogueEntryGateway>()
            .DeleteCatalogueEntryAsync(Id(id), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
