using Microsoft.Extensions.Logging;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Results;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using Minioasis.Koha.Tests.Titles.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Koha.Tests.Titles.Adapters;

public sealed class KohaAddCopyAdapterTests
{
    [Fact]
    public async Task Sends_one_post_with_the_barcode_the_shelf_mark_and_the_library_and_no_item_type()
    {
        using var host = new KohaTestHost(api: Answer(Created));

        await AddAsync(host, KohaTitles.Copy("b000123", "851.486 8563:2"));

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/biblios/42/items"), request.Uri);
        Assert.Equal("application/json", request.MediaType);
        var body = JsonNode.Parse(request.Body!);
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                { "external_id": "b000123", "callnumber": "851.486 8563:2",
                  "home_library_id": "MAIN", "holding_library_id": "MAIN" }
                """),
            body), body?.ToJsonString());
    }

    [Fact]
    public async Task A_copy_without_a_shelf_mark_is_sent_without_a_call_number()
    {
        using var host = new KohaTestHost(api: Answer(Created));

        await AddAsync(host, KohaTitles.Copy("B1"));

        var body = JsonNode.Parse(Assert.Single(host.Api.Requests).Body!);
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""{ "external_id": "B1", "home_library_id": "MAIN", "holding_library_id": "MAIN" }"""),
            body), body?.ToJsonString());
    }

    [Fact]
    public async Task Brief_032_a_copy_with_a_source_is_sent_with_the_entry_number_as_the_acquisition_source()
    {
        using var host = new KohaTestHost(api: Answer(Created));

        await AddAsync(host, KohaTitles.Copy("B1", sourceId: "8"));

        var body = JsonNode.Parse(Assert.Single(host.Api.Requests).Body!);
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                { "external_id": "B1", "acquisition_source": "8",
                  "home_library_id": "MAIN", "holding_library_id": "MAIN" }
                """),
            body), body?.ToJsonString());
    }

    [Fact]
    public async Task Rule_031_1_a_copy_with_a_price_is_sent_with_it_as_the_replacement_price()
    {
        using var host = new KohaTestHost(api: Answer(Created));

        await AddAsync(host, KohaTitles.Copy("B1", price: 45.90m));

        var body = JsonNode.Parse(Assert.Single(host.Api.Requests).Body!);
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""
                { "external_id": "B1", "replacement_price": 45.9,
                  "home_library_id": "MAIN", "holding_library_id": "MAIN" }
                """),
            body), body?.ToJsonString());
    }

    [Theory]
    [InlineData(0.01)]
    [InlineData(999999.99)]
    [InlineData(12.3)]
    public async Task Rule_031_1_every_price_is_sent_exactly(double expected)
    {
        using var host = new KohaTestHost(api: Answer(Created));

        await AddAsync(host, KohaTitles.Copy("B1", price: (decimal)expected));

        var body = JsonNode.Parse(Assert.Single(host.Api.Requests).Body!)!;
        Assert.Equal((decimal)expected, decimal.Parse(body["replacement_price"]!.ToJsonString(), System.Globalization.CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData(45.9, 45.9)]
    [InlineData(0.0, null)]
    [InlineData(null, null)]
    public async Task Rule_031_1_a_201_has_kohas_replacement_price_and_none_for_0_or_null(double? price, double? expected)
    {
        using var host = new KohaTestHost(api: Answer(() => Item(17, "B1", null, price: price)));

        var result = await AddAsync(host, KohaTitles.Copy("B1"));

        Assert.Equal((decimal?)expected, result.Copy!.Price);
    }

    [Fact]
    public async Task Rule_013_10_a_201_is_the_copy_that_koha_created()
    {
        using var host = new KohaTestHost(api: Answer(() => Item(17, "B000123", null, source: "Book Fair")));

        var result = await AddAsync(host, KohaTitles.Copy("B000123"));

        Assert.True(result.IsAdded);
        Assert.Equal(new StoredCopy(17, "B000123", null, "Book Fair", null), result.Copy);
    }

    /// <summary>The answers that staff can act on: a barcode in use and a title that Koha does not have.</summary>
    public static TheoryData<string, Func<HttpResponseMessage>, AddCopyOutcome> KohaAnswers => new()
    {
        { "409", () => KohaResponses.Json(HttpStatusCode.Conflict, """{"error":"Duplicate barcode."}"""), AddCopyOutcome.BarcodeInUse },
        { "409 that cannot be read", () => KohaResponses.Json(HttpStatusCode.Conflict, "<html></html>", "text/html"), AddCopyOutcome.BarcodeInUse },
        { "404", () => KohaTitles.BiblioNotFound(), AddCopyOutcome.TitleNotFound },
    };

    /// <summary>The answers that the adapter cannot use: one status of the shared translation, and each answer that only this adapter judges.</summary>
    public static TheoryData<string, Func<HttpResponseMessage>, string> FailedAnswers => new()
    {
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"Something went wrong","error_code":"internal_server_error"}"""), "koha.unavailable" },
        { "200", () => Item(17, "B1", null, HttpStatusCode.OK), "koha.invalid_response" },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"errors":[{"message":"Expected string","path":"/body/external_id"}]}"""), "koha.invalid_response" },
        { "201 item_id 0", () => Item(0, "B1", null), "koha.invalid_response" },
        { "201 not JSON", () => KohaResponses.Json(HttpStatusCode.Created, "<html></html>", "text/html"), "koha.invalid_response" },
        { "201 null", () => KohaResponses.Json(HttpStatusCode.Created, "null"), "koha.invalid_response" },
    };

    [Theory]
    [MemberData(nameof(KohaAnswers))]
    public async Task Rules_013_9_and_10_translate_each_answer_of_koha_and_send_the_write_once(
        string name,
        Func<HttpResponseMessage> answer,
        AddCopyOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var result = await AddAsync(host, KohaTitles.Copy("B1"));

        Assert.True(expected == result.Outcome, $"{name}: expected {expected}, got {result.Outcome}.");
        Assert.Single(host.Api.Requests);
    }

    [Theory]
    [MemberData(nameof(FailedAnswers))]
    public async Task Rules_013_9_and_10_translate_each_failed_answer_of_koha_and_send_the_write_once(
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => AddAsync(host, KohaTitles.Copy("B1")));

        Assert.True(code == failure.Failure.Code, $"{name}: expected {code}, got {failure.Failure.Code}.");
        Assert.Single(host.Api.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task An_outcome_that_staff_can_act_on_logs_no_warning(HttpStatusCode status)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"x"}""")));

        await AddAsync(host, KohaTitles.Copy("B1"));

        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Fact]
    public async Task A_koha_failure_logs_the_title_and_the_status()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Status(HttpStatusCode.ServiceUnavailable)));

        await Assert.ThrowsAsync<KohaFailedException>(() => AddAsync(host, KohaTitles.Copy("B1")));

        var entry = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains("for title 42 answered with status 503.", entry.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Rules_013_9_and_10_a_connection_failure_is_unavailable_and_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => AddAsync(host, KohaTitles.Copy("B1")));

        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rules_013_9_and_10_the_deadline_expiring_is_unavailable_and_the_write_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return Created();
        });

        var pending = host.Resolve<IAddCopyGateway>().AddCopyAsync(KohaTitles.Id(42), KohaTitles.Copy("B1"), CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
        Assert.Single(host.Api.Requests);
    }

    private static HttpResponseMessage Created() => Item(17, "B1", null);

    /// <summary>Koha's answer to <c>addBiblioItem</c>, shaped as the test Koha (26.11) sent it on 2026-12-09.</summary>
    private static HttpResponseMessage Item(
        int itemId,
        string? barcode,
        string? callNumber,
        HttpStatusCode status = HttpStatusCode.Created,
        string? source = null,
        double? price = null) =>
        KohaResponses.Json(status, new JsonObject
        {
            ["acquisition_date"] = "2026-12-10",
            ["acquisition_source"] = source,
            ["biblio_id"] = 42,
            ["bookable"] = false,
            ["callnumber"] = callNumber,
            ["checkouts_count"] = 0,
            ["damaged_status"] = 0,
            ["effective_item_type_id"] = "BK",
            ["external_id"] = barcode,
            ["holding_library_id"] = "MAIN",
            ["holds_count"] = null,
            ["home_library_id"] = "MAIN",
            ["item_id"] = itemId,
            ["item_type_id"] = "BK",
            ["last_seen_date"] = "2026-12-10T00:17:24+08:00",
            ["lost_status"] = 0,
            ["not_for_loan_status"] = 0,
            ["replacement_price"] = price,
            ["replacement_price_date"] = "2026-12-10",
            ["timestamp"] = "2026-12-10T00:17:24+08:00",
            ["withdrawn"] = 0,
        }.ToJsonString(), "application/json;charset=UTF-8");

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(
        Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<AddCopyGatewayResult> AddAsync(KohaTestHost host, NewCopy copy) =>
        host.Resolve<IAddCopyGateway>()
            .AddCopyAsync(KohaTitles.Id(42), copy, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
