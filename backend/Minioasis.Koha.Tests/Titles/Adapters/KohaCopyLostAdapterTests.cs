using Microsoft.Extensions.Logging;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Results;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using Minioasis.Koha.Tests.Titles.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Koha.Tests.Titles.Adapters;

public sealed class KohaCopyLostAdapterTests
{
    [Fact]
    public async Task The_read_asks_for_every_item_of_the_title_with_its_status_and_returns_the_copys_status()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaTitles.Items(
            KohaTitles.CopyJson(16, status: """["available"]"""),
            KohaTitles.CopyJson(17, status: """["checked_out","on_hold"]"""))));

        var result = await ReadAsync(host);

        Assert.True(result.IsFound);
        Assert.Equal(["checked_out", "on_hold"], result.Status);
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

        Assert.Equal(ReadCopyOutcome.CopyNotFound, (await ReadAsync(otherCopy)).Outcome);
        Assert.Equal(ReadCopyOutcome.CopyNotFound, (await ReadAsync(noTitle)).Outcome);
        Assert.DoesNotContain(otherCopy.Logs.Entries.Concat(noTitle.Logs.Entries), entry => entry.Level >= LogLevel.Warning);
    }

    public static TheoryData<string, Func<HttpResponseMessage>, ReadCopyOutcome> ReadAnswers => new()
    {
        { "401 twice", () => KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Invalid token"}""", KohaResponses.Utf8WithoutHyphen), ReadCopyOutcome.AuthenticationFailed },
        { "403", () => KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"Forbidden"}"""), ReadCopyOutcome.AuthenticationFailed },
        { "429", () => KohaResponses.Status(HttpStatusCode.TooManyRequests), ReadCopyOutcome.Unavailable },
        { "503", () => KohaResponses.Status(HttpStatusCode.ServiceUnavailable), ReadCopyOutcome.Unavailable },
        { "cut off", () => KohaResponses.CutOff(HttpStatusCode.OK, "[{"), ReadCopyOutcome.Unavailable },
        { "404 without not_found", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"x"}"""), ReadCopyOutcome.InvalidResponse },
        { "200 object", () => KohaResponses.Json(HttpStatusCode.OK, "{}"), ReadCopyOutcome.InvalidResponse },
        { "200 null entry", () => KohaResponses.Json(HttpStatusCode.OK, "[null]"), ReadCopyOutcome.InvalidResponse },
        { "item_id text", () => KohaTitles.Items("""{"item_id":"17","_status":["available"]}"""), ReadCopyOutcome.InvalidResponse },
        { "without _status", () => KohaTitles.Items("""{"item_id":17}"""), ReadCopyOutcome.InvalidResponse },
        { "_status text", () => KohaTitles.Items(KohaTitles.CopyJson(17, status: "\"lost\"")), ReadCopyOutcome.InvalidResponse },
    };

    [Theory]
    [MemberData(nameof(ReadAnswers))]
    public async Task Translates_each_answer_to_the_read_as_brief_001_does(string name, Func<HttpResponseMessage> answer, ReadCopyOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var result = await ReadAsync(host);

        Assert.True(expected == result.Outcome, $"{name}: expected {expected}, got {result.Outcome}.");
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task Rule_031_4_sends_one_put_with_only_the_lost_status(bool lost, int expected)
    {
        using var host = new KohaTestHost(api: Answer(Changed));

        var outcome = await SetAsync(host, lost);

        Assert.Equal(SetCopyLostOutcome.Changed, outcome);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/biblios/42/items/17"), request.Uri);
        Assert.Equal("application/json", request.MediaType);
        var body = JsonNode.Parse(request.Body!);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse($$"""{ "lost_status": {{expected}} }"""), body), body?.ToJsonString());
    }

    public static TheoryData<string, Func<HttpResponseMessage>, SetCopyLostOutcome> WriteAnswers => new()
    {
        { "404", () => KohaResponses.ItemNotFound(), SetCopyLostOutcome.CopyNotFound },
        { "404 of the title", KohaTitles.BiblioNotFound, SetCopyLostOutcome.CopyNotFound },
        { "401", () => KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Invalid token"}"""), SetCopyLostOutcome.AuthenticationFailed },
        { "403", () => KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"Forbidden"}"""), SetCopyLostOutcome.AuthenticationFailed },
        { "429", () => KohaResponses.Status(HttpStatusCode.TooManyRequests), SetCopyLostOutcome.Unavailable },
        { "500", () => KohaResponses.Status(HttpStatusCode.InternalServerError), SetCopyLostOutcome.Unavailable },
        { "cut off", () => KohaResponses.CutOff(HttpStatusCode.OK, """{"item_id":1"""), SetCopyLostOutcome.Unavailable },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"x"}"""), SetCopyLostOutcome.InvalidResponse },
        { "301", () => KohaResponses.Redirect(), SetCopyLostOutcome.InvalidResponse },
    };

    [Theory]
    [MemberData(nameof(WriteAnswers))]
    public async Task Rule_031_4_translates_each_answer_of_koha_and_sends_the_write_once(
        string name,
        Func<HttpResponseMessage> answer,
        SetCopyLostOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var outcome = await SetAsync(host, lost: true);

        Assert.True(expected == outcome, $"{name}: expected {expected}, got {outcome}.");
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_031_4_a_connection_failure_is_unavailable_and_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        Assert.Equal(SetCopyLostOutcome.Unavailable, await SetAsync(host, lost: true));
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

        var pending = host.Resolve<ICopyLostGateway>()
            .SetCopyLostAsync(KohaTitles.Id(42), KohaTitles.CopyId(17), lost: false, CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal(SetCopyLostOutcome.Unavailable, await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task No_token_is_an_authentication_failure_and_nothing_is_sent()
    {
        using var host = new KohaTestHost(oauth: (_, _) => Task.FromResult(
            KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"access_denied"}""", KohaResponses.Utf8WithoutHyphen)));

        Assert.Equal(SetCopyLostOutcome.AuthenticationFailed, await SetAsync(host, lost: true));
        Assert.Equal(ReadCopyOutcome.AuthenticationFailed, (await ReadAsync(host)).Outcome);
        Assert.Empty(host.Api.Requests);
    }

    [Fact]
    public async Task A_404_on_the_write_logs_no_warning_and_a_koha_failure_logs_one()
    {
        using var notFound = new KohaTestHost(api: Answer(KohaResponses.ItemNotFound));
        using var failed = new KohaTestHost(api: Answer(() => KohaResponses.Status(HttpStatusCode.InternalServerError)));

        await SetAsync(notFound, lost: true);
        await SetAsync(failed, lost: true);

        Assert.DoesNotContain(notFound.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
        Assert.Contains(failed.Logs.Entries, entry => entry.Level == LogLevel.Warning);
    }

    /// <summary>Koha's answer to <c>updateBiblioItem</c>: the item, shortened.</summary>
    private static HttpResponseMessage Changed() => KohaResponses.Item(17, 42, "B1", null);

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(
        Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<CopyStatusGatewayResult> ReadAsync(KohaTestHost host) =>
        host.Resolve<ICopyLostGateway>()
            .ReadCopyStatusAsync(KohaTitles.Id(42), KohaTitles.CopyId(17), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static Task<SetCopyLostOutcome> SetAsync(KohaTestHost host, bool lost) =>
        host.Resolve<ICopyLostGateway>()
            .SetCopyLostAsync(KohaTitles.Id(42), KohaTitles.CopyId(17), lost, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
