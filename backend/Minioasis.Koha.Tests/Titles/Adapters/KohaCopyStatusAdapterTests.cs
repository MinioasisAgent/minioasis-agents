using Microsoft.Extensions.Logging;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using Minioasis.Koha.Tests.Titles.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Koha.Tests.Titles.Adapters;

public sealed class KohaCopyStatusAdapterTests
{
    [Fact]
    public async Task The_read_asks_for_every_item_of_the_title_with_its_status_and_returns_the_copys_status()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaTitles.Items(
            KohaTitles.CopyJson(16, status: """["available"]"""),
            KohaTitles.CopyJson(17, status: """["checked_out","on_hold"]"""))));

        Assert.Equal(["checked_out", "on_hold"], await ReadAsync(host));
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/biblios/42/items?_per_page=-1"), request.Uri);
        Assert.Equal(["_status"], request.Headers.GetValues("x-koha-embed"));
        Assert.Null(request.Body);
    }

    [Fact]
    public async Task A_copy_that_the_title_does_not_have_and_a_title_that_koha_does_not_have_are_not_found_without_a_warning()
    {
        using var otherCopy = new KohaTestHost(api: Answer(() => KohaTitles.Items(KohaTitles.CopyJson(16))));
        using var noTitle = new KohaTestHost(api: Answer(KohaTitles.BiblioNotFound));

        Assert.Null(await ReadAsync(otherCopy));
        Assert.Null(await ReadAsync(noTitle));
        Assert.DoesNotContain(otherCopy.Logs.Entries.Concat(noTitle.Logs.Entries), entry => entry.Level >= LogLevel.Warning);
    }

    /// <summary>The answers that the adapter cannot use: one status of the shared translation, and each answer that only this adapter judges.</summary>
    public static TheoryData<string, Func<HttpResponseMessage>, string> ReadFailedAnswers => new()
    {
        { "503", () => KohaResponses.Status(HttpStatusCode.ServiceUnavailable), "koha.unavailable" },
        { "404 without not_found", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"x"}"""), "koha.invalid_response" },
        { "200 object", () => KohaResponses.Json(HttpStatusCode.OK, "{}"), "koha.invalid_response" },
        { "200 null entry", () => KohaResponses.Json(HttpStatusCode.OK, "[null]"), "koha.invalid_response" },
        { "item_id text", () => KohaTitles.Items("""{"item_id":"17","_status":["available"]}"""), "koha.invalid_response" },
        { "without _status", () => KohaTitles.Items("""{"item_id":17}"""), "koha.invalid_response" },
        { "_status text", () => KohaTitles.Items(KohaTitles.CopyJson(17, status: "\"lost\"")), "koha.invalid_response" },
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

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task Rule_031_4_sends_one_put_with_only_the_lost_status(bool lost, int expected)
    {
        using var host = new KohaTestHost(api: Answer(Changed));

        Assert.True(await SetAsync(host, lost));
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/biblios/42/items/17"), request.Uri);
        Assert.Equal("application/json", request.MediaType);
        var body = JsonNode.Parse(request.Body!);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse($$"""{ "lost_status": {{expected}} }"""), body), body?.ToJsonString());
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task Rule_055_3_sends_one_put_with_only_withdrawn(bool withdrawn, int expected)
    {
        using var host = new KohaTestHost(api: Answer(Changed));

        Assert.True(await SetWithdrawnAsync(host, withdrawn));
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/biblios/42/items/17"), request.Uri);
        var body = JsonNode.Parse(request.Body!);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse($$"""{ "withdrawn": {{expected}} }"""), body), body?.ToJsonString());
    }

    [Fact]
    public async Task Rule_055_3_a_404_is_no_such_copy_and_a_failure_is_translated_and_each_write_is_sent_once()
    {
        using var notFound = new KohaTestHost(api: Answer(KohaResponses.ItemNotFound));
        using var failed = new KohaTestHost(api: Answer(() => KohaResponses.Status(HttpStatusCode.InternalServerError)));

        Assert.False(await SetWithdrawnAsync(notFound, withdrawn: true));
        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => SetWithdrawnAsync(failed, withdrawn: true));

        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
        Assert.Single(notFound.Api.Requests);
        Assert.Single(failed.Api.Requests);
    }

    public static TheoryData<string, Func<HttpResponseMessage>> WriteNotFoundAnswers => new()
    {
        { "404", () => KohaResponses.ItemNotFound() },
        { "404 of the title", KohaTitles.BiblioNotFound },
    };

    /// <summary>The answers that the adapter cannot use: one status of the shared translation, and each answer that only this adapter judges.</summary>
    public static TheoryData<string, Func<HttpResponseMessage>, string> WriteFailedAnswers => new()
    {
        { "500", () => KohaResponses.Status(HttpStatusCode.InternalServerError), "koha.unavailable" },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"x"}"""), "koha.invalid_response" },
    };

    [Theory]
    [MemberData(nameof(WriteNotFoundAnswers))]
    public async Task Rule_031_4_a_404_is_no_such_copy_and_the_write_is_sent_once(string name, Func<HttpResponseMessage> answer)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        Assert.False(await SetAsync(host, lost: true), name);
        Assert.Single(host.Api.Requests);
    }

    [Theory]
    [MemberData(nameof(WriteFailedAnswers))]
    public async Task Rule_031_4_translates_each_failed_answer_of_koha_and_sends_the_write_once(
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => SetAsync(host, lost: true));

        Assert.True(code == failure.Failure.Code, $"{name}: expected {code}, got {failure.Failure.Code}.");
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_031_4_a_connection_failure_is_unavailable_and_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        Assert.Same(KohaErrorDefinitions.Unavailable, (await Assert.ThrowsAsync<KohaFailedException>(() => SetAsync(host, lost: true))).Failure);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_031_4_the_deadline_expiring_is_unavailable_and_the_write_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return Changed();
        });

        var pending = host.Resolve<ICopyStatusGateway>()
            .SetCopyLostAsync(KohaTitles.Id(42), KohaTitles.CopyId(17), lost: false, CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        await Assert.ThrowsAsync<KohaFailedException>(() => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task A_404_on_the_write_logs_no_warning_and_a_koha_failure_logs_one()
    {
        using var notFound = new KohaTestHost(api: Answer(KohaResponses.ItemNotFound));
        using var failed = new KohaTestHost(api: Answer(() => KohaResponses.Status(HttpStatusCode.InternalServerError)));

        await SetAsync(notFound, lost: true);
        await Assert.ThrowsAsync<KohaFailedException>(() => SetAsync(failed, lost: true));

        Assert.DoesNotContain(notFound.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
        Assert.Contains(failed.Logs.Entries, entry => entry.Level == LogLevel.Warning);
    }

    /// <summary>Koha's answer to <c>updateBiblioItem</c>: the item, shortened.</summary>
    private static HttpResponseMessage Changed() => KohaResponses.Item(17, 42, "B1", null);

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(
        Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<IReadOnlyList<string>?> ReadAsync(KohaTestHost host) =>
        host.Resolve<ICopyStatusGateway>()
            .ReadCopyStatusAsync(KohaTitles.Id(42), KohaTitles.CopyId(17), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static Task<bool> SetAsync(KohaTestHost host, bool lost) =>
        host.Resolve<ICopyStatusGateway>()
            .SetCopyLostAsync(KohaTitles.Id(42), KohaTitles.CopyId(17), lost, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static Task<bool> SetWithdrawnAsync(KohaTestHost host, bool withdrawn) =>
        host.Resolve<ICopyStatusGateway>()
            .SetCopyWithdrawnAsync(KohaTitles.Id(42), KohaTitles.CopyId(17), withdrawn, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
