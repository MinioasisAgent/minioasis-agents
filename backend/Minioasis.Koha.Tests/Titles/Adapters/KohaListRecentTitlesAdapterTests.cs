using Microsoft.Extensions.Logging;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using Minioasis.Koha.Tests.Titles.TestDoubles;
using System.Net;
using Xunit;

namespace Minioasis.Koha.Tests.Titles.Adapters;

public sealed class KohaListRecentTitlesAdapterTests
{
    /// <summary>Two entries shaped as the test Koha (26.11) returned them to <c>listBiblio</c> on 2026-12-09, shortened.</summary>
    private const string Biblios = """
        [
          {"abstract":null,"author":"羅智成","biblio_id":352,"copyright_date":null,"creation_date":"2026-12-10","isbn":"9789570812345","item_type":"BK","publisher":"聯經","serial":false,"timestamp":"2026-12-10T00:17:21+08:00","title":"光之書"},
          {"abstract":null,"author":null,"biblio_id":90,"creation_date":"2026-11-26","isbn":null,"serial":false,"title":null}
        ]
        """;

    [Fact]
    public async Task Asks_for_the_titles_with_the_highest_numbers_as_json()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, "[]")));

        await ListAsync(host, 10);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/biblios?_order_by=-biblio_id&_per_page=10"), request.Uri);
        Assert.Equal("application/json", Assert.Single(request.Headers.Accept).MediaType);
        Assert.Null(request.Body);
    }

    [Fact]
    public async Task Returns_each_title_with_its_number_title_author_and_isbn()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, Biblios, KohaResponses.Utf8WithoutHyphen)));

        var result = await ListAsync(host, 10);

        Assert.True(result.IsListed);
        Assert.Equal(
            [(352, "光之書", "羅智成", "9789570812345"), (90, null, null, null)],
            result.Entries.Select(title => (title.Id.Value, title.Title, title.Author, title.Isbn)));
    }

    public static TheoryData<string, Func<HttpResponseMessage>, ListOutcome> KohaAnswers => new()
    {
        { "401 twice", () => KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Invalid token"}""", KohaResponses.Utf8WithoutHyphen), ListOutcome.AuthenticationFailed },
        { "403", () => KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"Forbidden"}""", KohaResponses.Utf8WithoutHyphen), ListOutcome.AuthenticationFailed },
        { "429", () => KohaResponses.Status(HttpStatusCode.TooManyRequests), ListOutcome.Unavailable },
        { "500", () => KohaResponses.Status(HttpStatusCode.InternalServerError), ListOutcome.Unavailable },
        { "503", () => KohaResponses.Json(HttpStatusCode.ServiceUnavailable, """{"error":"Under maintenance"}"""), ListOutcome.Unavailable },
        { "cut off", () => KohaResponses.CutOff(HttpStatusCode.OK, "[{"), ListOutcome.Unavailable },
        { "406", () => KohaResponses.Json(HttpStatusCode.NotAcceptable, """["application/json"]"""), ListOutcome.InvalidResponse },
        { "404", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"x","error_code":"not_found"}"""), ListOutcome.InvalidResponse },
        { "301", () => KohaResponses.Redirect(), ListOutcome.InvalidResponse },
        { "200 object", () => KohaResponses.Json(HttpStatusCode.OK, "{}"), ListOutcome.InvalidResponse },
        { "200 not JSON", () => KohaResponses.Json(HttpStatusCode.OK, "<html></html>", "text/html"), ListOutcome.InvalidResponse },
        { "200 null entry", () => KohaResponses.Json(HttpStatusCode.OK, "[null]"), ListOutcome.InvalidResponse },
        { "without biblio_id", () => KohaResponses.Json(HttpStatusCode.OK, """[{"title":"T"}]"""), ListOutcome.InvalidResponse },
        { "biblio_id 0", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":0}]"""), ListOutcome.InvalidResponse },
        { "biblio_id text", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":"5"}]"""), ListOutcome.InvalidResponse },
        { "title a number", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":5,"title":5}]"""), ListOutcome.InvalidResponse },
        { "author an unpaired surrogate", () => KohaResponses.Json(HttpStatusCode.OK, """[{"biblio_id":5,"author":"\ud800"}]"""), ListOutcome.InvalidResponse },
        { "isbn invalid UTF-8", () => KohaResponses.JsonWithInvalidUtf8(HttpStatusCode.OK, """[{"biblio_id":5,"isbn":"97#"}]""", "#"), ListOutcome.InvalidResponse },
    };

    [Theory]
    [MemberData(nameof(KohaAnswers))]
    public async Task Translates_each_failure_answer_of_koha_as_brief_001_does(string name, Func<HttpResponseMessage> answer, ListOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var result = await ListAsync(host, 10);

        Assert.True(expected == result.Outcome, $"{name}: expected {expected}, got {result.Outcome}.");
        Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task A_connection_failure_is_unavailable()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        Assert.Equal(ListOutcome.Unavailable, (await ListAsync(host, 10)).Outcome);
    }

    [Fact]
    public async Task The_deadline_expiring_is_unavailable()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaResponses.Json(HttpStatusCode.OK, "[]");
        });

        var pending = host.Resolve<IListRecentTitlesGateway>().ListRecentTitlesAsync(10, CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var result = await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
        Assert.Equal(ListOutcome.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task No_token_is_an_authentication_failure()
    {
        using var host = new KohaTestHost(oauth: (_, _) => Task.FromResult(
            KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"access_denied"}""", KohaResponses.Utf8WithoutHyphen)));

        Assert.Equal(ListOutcome.AuthenticationFailed, (await ListAsync(host, 10)).Outcome);
        Assert.Empty(host.Api.Requests);
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(
        Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<ListGatewayResult<RecentTitle>> ListAsync(KohaTestHost host, int count) =>
        host.Resolve<IListRecentTitlesGateway>()
            .ListRecentTitlesAsync(count, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
