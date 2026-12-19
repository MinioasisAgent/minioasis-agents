using Microsoft.Extensions.Logging;
using Minioasis.Application.Shared.Errors;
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
    public async Task Rule_5_sends_one_put_with_only_the_barcode_the_shelf_mark_the_source_and_the_price()
    {
        using var host = new KohaTestHost(api: Answer(Updated));

        var outcome = await UpdateAsync(host, KohaTitles.Copy("b000123", "851.486 8563:2", "誠品書店", 45.90m));

        Assert.Equal(UpdateCopyOutcome.Updated, outcome);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/biblios/42/items/17"), request.Uri);
        Assert.Equal("application/json", request.MediaType);
        AssertBody("""{ "external_id": "b000123", "callnumber": "851.486 8563:2", "acquisition_source": "誠品書店", "replacement_price": 45.90 }""", request.Body);
    }

    [Fact]
    public async Task Rule_5_and_rule_031_1_an_empty_shelf_mark_no_source_and_no_price_are_sent_as_null_so_that_koha_clears_them()
    {
        using var host = new KohaTestHost(api: Answer(Updated));

        await UpdateAsync(host, KohaTitles.Copy("B1"));

        AssertBody("""{ "external_id": "B1", "callnumber": null, "acquisition_source": null, "replacement_price": null }""", Assert.Single(host.Api.Requests).Body);
    }

    [Fact]
    public async Task Rule_026_5_the_read_of_the_copy_asks_for_the_item_and_returns_its_source()
    {
        using var host = new KohaTestHost(api: Answer(
            () => KohaResponses.Json(HttpStatusCode.OK, KohaResponses.ItemJson(17, 42, "B1", null, "誠品書店"))));

        Assert.Equal(new CopySource("誠品書店"), await ReadAsync(host));
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/items/17"), request.Uri);
    }

    [Fact]
    public async Task Rule_026_5_an_item_without_a_source_has_none()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Item(17, 42, "B1", null)));

        Assert.Equal(new CopySource(null), await ReadAsync(host));
    }

    [Fact]
    public async Task Rule_026_5_an_item_of_another_title_is_not_found()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Item(17, 99, "B1", null)));

        Assert.Null(await ReadAsync(host));
    }

    /// <summary>The answers that the adapter cannot use: one status of the shared translation, and each answer that only this adapter judges.</summary>
    public static TheoryData<string, Func<HttpResponseMessage>, string> ReadFailedAnswers => new()
    {
        { "404 without a code", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Not found"}"""), "koha.invalid_response" },
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"Something went wrong"}"""), "koha.unavailable" },
        { "200 with another item", () => KohaResponses.Item(18, 42, "B1", null), "koha.invalid_response" },
    };

    [Fact]
    public async Task Rule_026_5_a_404_not_found_of_the_read_is_no_such_copy()
    {
        using var host = new KohaTestHost(api: Answer(KohaResponses.ItemNotFound));

        Assert.Null(await ReadAsync(host));
    }

    [Theory]
    [MemberData(nameof(ReadFailedAnswers))]
    public async Task Rule_026_5_the_read_of_the_copy_translates_each_failed_answer_as_in_brief_001(
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => ReadAsync(host));

        Assert.True(code == failure.Failure.Code, $"{name}: expected {code}, got {failure.Failure.Code}.");
    }

    public static TheoryData<string, Func<HttpResponseMessage>, UpdateCopyOutcome> KohaAnswers => new()
    {
        { "409", () => KohaResponses.Json(HttpStatusCode.Conflict, """{"error":"Duplicate barcode."}"""), UpdateCopyOutcome.BarcodeInUse },
        { "404", () => KohaResponses.ItemNotFound(), UpdateCopyOutcome.CopyNotFound },
    };

    /// <summary>The answers that the adapter cannot use: one status of the shared translation, and each answer that only this adapter judges.</summary>
    public static TheoryData<string, Func<HttpResponseMessage>, string> FailedAnswers => new()
    {
        { "500", () => KohaResponses.Status(HttpStatusCode.InternalServerError), "koha.unavailable" },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"x"}"""), "koha.invalid_response" },
    };

    [Theory]
    [MemberData(nameof(KohaAnswers))]
    public async Task Rules_5_and_8_translate_each_refusal_of_koha_and_send_the_write_once(
        string name,
        Func<HttpResponseMessage> answer,
        UpdateCopyOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var outcome = await UpdateAsync(host, KohaTitles.Copy("B1"));

        Assert.True(expected == outcome, $"{name}: expected {expected}, got {outcome}.");
        Assert.Single(host.Api.Requests);
    }

    [Theory]
    [MemberData(nameof(FailedAnswers))]
    public async Task Rules_5_and_8_translate_each_failed_answer_of_koha_and_send_the_write_once(
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => UpdateAsync(host, KohaTitles.Copy("B1")));

        Assert.True(code == failure.Failure.Code, $"{name}: expected {code}, got {failure.Failure.Code}.");
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_8_a_connection_failure_is_unavailable_and_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        Assert.Same(KohaErrorDefinitions.Unavailable, (await Assert.ThrowsAsync<KohaFailedException>(() => UpdateAsync(host, KohaTitles.Copy("B1")))).Failure);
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

        await Assert.ThrowsAsync<KohaFailedException>(() => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.Single(host.Api.Requests);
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

    private static Task<CopySource?> ReadAsync(KohaTestHost host) =>
        host.Resolve<IUpdateCopyGateway>()
            .ReadCopySourceAsync(KohaTitles.Id(42), KohaTitles.CopyId(17), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static Task<UpdateCopyOutcome> UpdateAsync(KohaTestHost host, NewCopy copy) =>
        host.Resolve<IUpdateCopyGateway>()
            .UpdateCopyAsync(KohaTitles.Id(42), KohaTitles.CopyId(17), copy, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
