using Microsoft.Extensions.Logging;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using Minioasis.Koha.Tests.Titles.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Koha.Tests.Titles.Adapters;

public sealed class KohaUpdateCopyAdapterTests
{
    [Fact]
    public async Task Rule_5_sends_one_put_with_only_the_barcode_and_the_shelf_mark()
    {
        using var host = new KohaTestHost(api: Answer(Updated));

        var outcome = await UpdateAsync(host, KohaTitles.Copy("b000123", "851.486 8563:2"));

        Assert.Equal(UpdateCopyOutcome.Updated, outcome);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/biblios/42/items/17"), request.Uri);
        Assert.Equal("application/json", request.MediaType);
        AssertBody("""{ "external_id": "b000123", "callnumber": "851.486 8563:2" }""", request.Body);
    }

    [Fact]
    public async Task Rule_5_an_empty_shelf_mark_is_sent_as_null_so_that_koha_clears_it()
    {
        using var host = new KohaTestHost(api: Answer(Updated));

        await UpdateAsync(host, KohaTitles.Copy("B1"));

        AssertBody("""{ "external_id": "B1", "callnumber": null }""", Assert.Single(host.Api.Requests).Body);
    }

    public static TheoryData<string, Func<HttpResponseMessage>, UpdateCopyOutcome> KohaAnswers => new()
    {
        { "409", () => KohaResponses.Json(HttpStatusCode.Conflict, """{"error":"Duplicate barcode."}"""), UpdateCopyOutcome.BarcodeInUse },
        { "404", () => KohaResponses.ItemNotFound(), UpdateCopyOutcome.CopyNotFound },
        { "401", () => KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Invalid token"}"""), UpdateCopyOutcome.AuthenticationFailed },
        { "403", () => KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"Forbidden"}"""), UpdateCopyOutcome.AuthenticationFailed },
        { "429", () => KohaResponses.Status(HttpStatusCode.TooManyRequests), UpdateCopyOutcome.Unavailable },
        { "500", () => KohaResponses.Status(HttpStatusCode.InternalServerError), UpdateCopyOutcome.Unavailable },
        { "cut off", () => KohaResponses.CutOff(HttpStatusCode.OK, """{"item_id":1"""), UpdateCopyOutcome.Unavailable },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"x"}"""), UpdateCopyOutcome.InvalidResponse },
        { "301", () => KohaResponses.Redirect(), UpdateCopyOutcome.InvalidResponse },
    };

    [Theory]
    [MemberData(nameof(KohaAnswers))]
    public async Task Rules_5_and_8_translate_each_answer_of_koha_and_send_the_write_once(
        string name,
        Func<HttpResponseMessage> answer,
        UpdateCopyOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var outcome = await UpdateAsync(host, KohaTitles.Copy("B1"));

        Assert.True(expected == outcome, $"{name}: expected {expected}, got {outcome}.");
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_8_a_connection_failure_is_unavailable_and_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        Assert.Equal(UpdateCopyOutcome.Unavailable, await UpdateAsync(host, KohaTitles.Copy("B1")));
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_8_the_deadline_expiring_is_unavailable_and_the_write_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return Updated();
        });

        var pending = host.Resolve<IUpdateCopyGateway>()
            .UpdateCopyAsync(KohaTitles.Id(42), KohaTitles.CopyId(17), KohaTitles.Copy("B1"), CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal(UpdateCopyOutcome.Unavailable, await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_8_no_token_is_an_authentication_failure_and_nothing_is_sent()
    {
        using var host = new KohaTestHost(oauth: (_, _) => Task.FromResult(
            KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"access_denied"}""", KohaResponses.Utf8WithoutHyphen)));

        Assert.Equal(UpdateCopyOutcome.AuthenticationFailed, await UpdateAsync(host, KohaTitles.Copy("B1")));
        Assert.Empty(host.Api.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task An_outcome_that_staff_can_act_on_logs_no_warning(HttpStatusCode status)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"x"}""")));

        await UpdateAsync(host, KohaTitles.Copy("B1"));

        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    private static HttpResponseMessage Updated() => KohaResponses.Item(17, 42, "B1", null);

    private static void AssertBody(string expected, string? body)
    {
        var sent = JsonNode.Parse(body!);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), sent), sent?.ToJsonString());
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(
        Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<UpdateCopyOutcome> UpdateAsync(KohaTestHost host, NewCopy copy) =>
        host.Resolve<IUpdateCopyGateway>()
            .UpdateCopyAsync(KohaTitles.Id(42), KohaTitles.CopyId(17), copy, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
