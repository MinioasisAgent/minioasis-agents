using Microsoft.Extensions.Logging;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using Minioasis.Koha.Tests.Titles.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Koha.Tests.Titles.Adapters;

/// <summary>The Koha adapter of <c>markCopyRepaired</c> (brief 044, part 3).</summary>
public sealed class KohaCopyDamagedAdapterTests
{
    [Theory]
    [InlineData("0", false)]
    [InlineData("1", true)]
    [InlineData("2", true)]
    public async Task The_read_asks_for_every_item_of_the_title_and_the_copy_is_damaged_when_its_damaged_status_is_not_0(
        string damagedStatus,
        bool damaged)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaTitles.Items(
            KohaTitles.CopyJson(16, damaged: "1"),
            KohaTitles.CopyJson(17, status: """["checked_out"]""", damaged: damagedStatus))));

        Assert.Equal(damaged, await ReadAsync(host));
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/biblios/42/items?_per_page=-1"), request.Uri);
        Assert.Null(request.Body);
    }

    [Fact]
    public async Task A_copy_that_the_title_does_not_have_and_a_title_that_koha_does_not_have_are_not_found_without_a_warning()
    {
        using var otherCopy = new KohaTestHost(api: Answer(() => KohaTitles.Items(KohaTitles.CopyJson(16, damaged: "1"))));
        using var noTitle = new KohaTestHost(api: Answer(KohaTitles.BiblioNotFound));

        Assert.Null(await ReadAsync(otherCopy));
        Assert.Null(await ReadAsync(noTitle));
        Assert.DoesNotContain(otherCopy.Logs.Entries.Concat(noTitle.Logs.Entries), entry => entry.Level >= LogLevel.Warning);
    }

    public static TheoryData<string, Func<HttpResponseMessage>, string> ReadFailedAnswers => new()
    {
        { "503", () => KohaResponses.Status(HttpStatusCode.ServiceUnavailable), "koha.unavailable" },
        { "404 without not_found", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"x"}"""), "koha.invalid_response" },
        { "200 object", () => KohaResponses.Json(HttpStatusCode.OK, "{}"), "koha.invalid_response" },
        { "200 null entry", () => KohaResponses.Json(HttpStatusCode.OK, "[null]"), "koha.invalid_response" },
        { "without damaged_status", () => KohaTitles.Items("""{"item_id":17}"""), "koha.invalid_response" },
        { "damaged_status null", () => KohaTitles.Items(KohaTitles.CopyJson(17, damaged: "null")), "koha.invalid_response" },
    };

    [Theory]
    [MemberData(nameof(ReadFailedAnswers))]
    public async Task Translates_each_failed_answer_to_the_read_as_brief_001_does(
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => ReadAsync(host));

        Assert.True(code == failure.Failure.Code, $"{name}: expected {code}, got {failure.Failure.Code}.");
    }

    [Fact]
    public async Task Sends_one_put_with_only_damaged_status_0()
    {
        using var host = new KohaTestHost(api: Answer(Changed));

        Assert.True(await ClearAsync(host));
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/biblios/42/items/17"), request.Uri);
        Assert.Equal("application/json", request.MediaType);
        var body = JsonNode.Parse(request.Body!);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{ "damaged_status": 0 }"""), body), body?.ToJsonString());
    }

    [Fact]
    public async Task A_404_on_the_write_is_no_such_copy_and_the_write_is_sent_once()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.ItemNotFound()));

        Assert.False(await ClearAsync(host));
        Assert.Single(host.Api.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "koha.unavailable")]
    [InlineData(HttpStatusCode.BadRequest, "koha.invalid_response")]
    public async Task A_failed_write_is_translated_as_brief_001_does_and_sent_once(HttpStatusCode status, string code)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"x"}""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => ClearAsync(host));

        Assert.Equal(code, failure.Failure.Code);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task A_connection_failure_on_the_write_is_unavailable_and_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        Assert.Same(KohaErrorDefinitions.Unavailable, (await Assert.ThrowsAsync<KohaFailedException>(() => ClearAsync(host))).Failure);
        Assert.Single(host.Api.Requests);
    }

    /// <summary>Koha's answer to <c>updateBiblioItem</c>: the item, shortened.</summary>
    private static HttpResponseMessage Changed() => KohaResponses.Item(17, 42, "B1", null);

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(
        Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<bool?> ReadAsync(KohaTestHost host) =>
        host.Resolve<ICopyDamagedGateway>()
            .IsCopyDamagedAsync(KohaTitles.Id(42), KohaTitles.CopyId(17), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static Task<bool> ClearAsync(KohaTestHost host) =>
        host.Resolve<ICopyDamagedGateway>()
            .ClearCopyDamagedAsync(KohaTitles.Id(42), KohaTitles.CopyId(17), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
