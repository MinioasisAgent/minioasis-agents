using Microsoft.Extensions.Logging;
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

public sealed class KohaAddTitleAdapterTests
{
    private static readonly NewTitle Complete = KohaTitles.Title(
        title: "光之書",
        materialTypeId: "BK",
        isbn: "978-957-08-1234-5",
        classMark: "851.486",
        author: "羅智成",
        publisherId: "12",
        seriesId: "31",
        subject: "現代詩",
        languageIds: ["chi", "eng"],
        tagIds: ["41", "40"],
        binding: "paperback");

    [Fact]
    public async Task Rules_013_7_and_032_sends_exactly_the_record_with_every_field_the_languages_in_one_041_and_each_tag_in_its_own_690()
    {
        using var host = new KohaTestHost(api: Answer(Created));

        await AddAsync(host, Complete);

        var request = Assert.Single(host.Api.Requests);
        AssertRecord(
            """
            {
              "leader": "00000nam a22000007a 4500",
              "fields": [
                { "020": { "ind1": " ", "ind2": " ", "subfields": [ { "a": "9789570812345" }, { "q": "paperback" } ] } },
                { "041": { "ind1": " ", "ind2": " ", "subfields": [ { "a": "chi" }, { "a": "eng" } ] } },
                { "084": { "ind1": " ", "ind2": " ", "subfields": [ { "a": "851.486" }, { "2": "ncsclt" } ] } },
                { "100": { "ind1": "1", "ind2": " ", "subfields": [ { "a": "羅智成" } ] } },
                { "245": { "ind1": "1", "ind2": "0", "subfields": [ { "a": "光之書" } ] } },
                { "264": { "ind1": " ", "ind2": "1", "subfields": [ { "b": "12" } ] } },
                { "490": { "ind1": "0", "ind2": " ", "subfields": [ { "a": "31" } ] } },
                { "653": { "ind1": " ", "ind2": " ", "subfields": [ { "a": "現代詩" } ] } },
                { "690": { "ind1": " ", "ind2": " ", "subfields": [ { "a": "41" } ] } },
                { "690": { "ind1": " ", "ind2": " ", "subfields": [ { "a": "40" } ] } },
                { "942": { "ind1": " ", "ind2": " ", "subfields": [ { "c": "BK" } ] } }
              ]
            }
            """,
            request.Body);
    }

    [Fact]
    public async Task Rule_013_7_leaves_out_every_field_without_a_value()
    {
        using var host = new KohaTestHost(api: Answer(Created));

        await AddAsync(host, KohaTitles.Title(title: "Plain", materialTypeId: "MAG"));

        AssertRecord(
            """
            {
              "leader": "00000nam a22000007a 4500",
              "fields": [
                { "245": { "ind1": "1", "ind2": "0", "subfields": [ { "a": "Plain" } ] } },
                { "942": { "ind1": " ", "ind2": " ", "subfields": [ { "c": "MAG" } ] } }
              ]
            }
            """,
            Assert.Single(host.Api.Requests).Body);
    }

    [Fact]
    public async Task Rule_032_1_writes_no_isbn_for_a_book_without_one_and_a_binding_in_020_alone()
    {
        using var host = new KohaTestHost(api: Answer(Created));

        await AddAsync(host, KohaTitles.Title(title: "Plain", binding: "spiral"));

        var fields = JsonNode.Parse(Assert.Single(host.Api.Requests).Body!)!["fields"]!.AsArray();
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""{ "020": { "ind1": " ", "ind2": " ", "subfields": [ { "q": "spiral" } ] } }"""),
            fields[0]));
    }

    [Fact]
    public async Task Sends_one_post_to_add_biblio_as_marc_in_json_confirmed_as_not_a_duplicate()
    {
        using var host = new KohaTestHost(api: Answer(Created));

        await AddAsync(host, Complete);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/biblios"), request.Uri);
        Assert.Equal("application/marc-in-json", request.MediaType);
        Assert.Equal(["1"], request.Headers.GetValues("x-confirm-not-duplicate"));
        Assert.Equal("application/json", Assert.Single(request.Headers.Accept).MediaType);
        Assert.Equal("Bearer", request.Authorization?.Scheme);
    }

    [Fact]
    public async Task Rule_013_10_a_200_with_a_positive_id_is_the_new_title()
    {
        using var host = new KohaTestHost(api: Answer(Created));

        var result = await AddAsync(host, Complete);

        Assert.True(result.IsAdded);
        Assert.Equal(42, result.TitleId.Value);
    }

    public static TheoryData<string, Func<HttpResponseMessage>, AddTitleOutcome> KohaAnswers => new()
    {
        { "401", () => KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Invalid token"}""", KohaResponses.Utf8WithoutHyphen), AddTitleOutcome.AuthenticationFailed },
        { "403", () => KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"Forbidden"}""", KohaResponses.Utf8WithoutHyphen), AddTitleOutcome.AuthenticationFailed },
        { "429", () => KohaResponses.Status(HttpStatusCode.TooManyRequests), AddTitleOutcome.Unavailable },
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"Something went wrong","error_code":"internal_server_error"}"""), AddTitleOutcome.Unavailable },
        { "502", () => KohaResponses.Status(HttpStatusCode.BadGateway), AddTitleOutcome.Unavailable },
        { "503", () => KohaResponses.Json(HttpStatusCode.ServiceUnavailable, """{"error":"Under maintenance"}"""), AddTitleOutcome.Unavailable },
        { "504", () => KohaResponses.Status(HttpStatusCode.GatewayTimeout), AddTitleOutcome.Unavailable },
        { "cut off", () => KohaResponses.CutOff(HttpStatusCode.OK, """{"id":4"""), AddTitleOutcome.Unavailable },
        { "201", () => KohaResponses.Json(HttpStatusCode.Created, """{"id":42}"""), AddTitleOutcome.InvalidResponse },
        { "301", () => KohaResponses.Redirect(), AddTitleOutcome.InvalidResponse },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"Invalid record"}"""), AddTitleOutcome.InvalidResponse },
        { "404", () => KohaResponses.Json(HttpStatusCode.NotFound, "<html></html>", "text/html"), AddTitleOutcome.InvalidResponse },
        { "406", () => KohaResponses.Json(HttpStatusCode.NotAcceptable, """["application/json"]"""), AddTitleOutcome.InvalidResponse },
        { "200 id 0", () => KohaResponses.Json(HttpStatusCode.OK, """{"id":0}"""), AddTitleOutcome.InvalidResponse },
        { "200 id negative", () => KohaResponses.Json(HttpStatusCode.OK, """{"id":-4}"""), AddTitleOutcome.InvalidResponse },
        { "200 id text", () => KohaResponses.Json(HttpStatusCode.OK, """{"id":"42"}"""), AddTitleOutcome.InvalidResponse },
        { "200 id too large", () => KohaResponses.Json(HttpStatusCode.OK, """{"id":2147483648}"""), AddTitleOutcome.InvalidResponse },
        { "200 id fraction", () => KohaResponses.Json(HttpStatusCode.OK, """{"id":4.2}"""), AddTitleOutcome.InvalidResponse },
        { "200 without id", () => KohaResponses.Json(HttpStatusCode.OK, "{}"), AddTitleOutcome.InvalidResponse },
        { "200 array", () => KohaResponses.Json(HttpStatusCode.OK, "[42]"), AddTitleOutcome.InvalidResponse },
        { "200 not JSON", () => KohaResponses.Json(HttpStatusCode.OK, "<html></html>", "text/html"), AddTitleOutcome.InvalidResponse },
        { "200 empty", () => KohaResponses.Status(HttpStatusCode.OK), AddTitleOutcome.InvalidResponse },
    };

    [Theory]
    [MemberData(nameof(KohaAnswers))]
    public async Task Rules_013_9_and_10_translate_each_answer_of_koha_and_send_the_write_once(
        string name,
        Func<HttpResponseMessage> answer,
        AddTitleOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var result = await AddAsync(host, Complete);

        Assert.True(expected == result.Outcome, $"{name}: expected {expected}, got {result.Outcome}.");
        Assert.Single(host.Api.Requests);
        Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task Rules_013_9_and_10_a_connection_failure_is_unavailable_and_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        var result = await AddAsync(host, Complete);

        Assert.Equal(AddTitleOutcome.Unavailable, result.Outcome);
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

        var pending = host.Resolve<IAddTitleGateway>().AddTitleAsync(Complete, CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var result = await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
        Assert.Equal(AddTitleOutcome.Unavailable, result.Outcome);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_013_10_no_token_is_an_authentication_failure_and_nothing_is_sent()
    {
        using var host = new KohaTestHost(oauth: (_, _) => Task.FromResult(
            KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"access_denied"}""", KohaResponses.Utf8WithoutHyphen)));

        var result = await AddAsync(host, Complete);

        Assert.Equal(AddTitleOutcome.AuthenticationFailed, result.Outcome);
        Assert.Empty(host.Api.Requests);
    }

    [Fact]
    public async Task Lets_the_callers_cancellation_travel_up_and_logs_no_failure()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return Created();
        });
        using var caller = new CancellationTokenSource();

        var pending = host.Resolve<IAddTitleGateway>().AddTitleAsync(Complete, caller.Token);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        await caller.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    private static HttpResponseMessage Created() => KohaResponses.Json(HttpStatusCode.OK, """{"id":42}""", "application/json;charset=UTF-8");

    private static void AssertRecord(string expected, string? body)
    {
        var sent = JsonNode.Parse(body!);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), sent), sent?.ToJsonString());
        Assert.Equal(["leader", "fields"], sent!.AsObject().Select(property => property.Key));
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(
        Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<AddTitleGatewayResult> AddAsync(KohaTestHost host, NewTitle title) =>
        host.Resolve<IAddTitleGateway>()
            .AddTitleAsync(title, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
