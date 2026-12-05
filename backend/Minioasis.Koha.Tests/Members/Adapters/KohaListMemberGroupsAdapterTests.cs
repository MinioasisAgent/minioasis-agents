using Microsoft.Extensions.Logging;
using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Results;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using Xunit;

namespace Minioasis.Koha.Tests.Members.Adapters;

public sealed class KohaListMemberGroupsAdapterTests
{
    private const string Groups = """
        [
          {"authorised_value_id":11,"category_name":"Bsort1","value":"FAMILY","description":"Family","opac_description":null,"image_url":null},
          {"authorised_value_id":12,"category_name":"Bsort1","value":"STU","description":null},
          {"authorised_value_id":13,"category_name":"Bsort1","value":"SEN","description":""}
        ]
        """;

    [Fact]
    public async Task Behavior_003_14_returns_every_value_of_bsort1_with_its_code_and_description()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, Groups)));

        var result = await ListAsync(host);

        Assert.True(result.IsListed);
        Assert.Equal(
            [new GroupValue("FAMILY", "Family"), new GroupValue("STU", null), new GroupValue("SEN", "")],
            result.Entries);
    }

    [Fact]
    public async Task Behavior_003_14_asks_for_every_value_of_bsort1_with_per_page_minus_1_and_without_a_body()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, "[]")));

        await ListAsync(host);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(
            new Uri("https://koha.test/api/v1/authorised_value_categories/Bsort1/authorised_values?_per_page=-1"),
            request.Uri);
        Assert.Null(request.Body);
    }

    [Fact]
    public async Task Behavior_003_19_returns_an_empty_list_when_koha_holds_none()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, "[]")));

        var result = await ListAsync(host);

        Assert.True(result.IsListed);
        Assert.Empty(result.Entries);
    }

    public static TheoryData<string, Func<HttpResponseMessage>, ListOutcome> KohaAnswers => new()
    {
        { "401 twice", () => KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Invalid token"}""", KohaResponses.Utf8WithoutHyphen), ListOutcome.AuthenticationFailed },
        { "403", () => KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"Forbidden"}""", KohaResponses.Utf8WithoutHyphen), ListOutcome.AuthenticationFailed },
        { "429", () => KohaResponses.Status(HttpStatusCode.TooManyRequests), ListOutcome.Unavailable },
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"Something went wrong","error_code":"internal_server_error"}"""), ListOutcome.Unavailable },
        { "503", () => KohaResponses.Json(HttpStatusCode.ServiceUnavailable, """{"error":"Under maintenance"}"""), ListOutcome.Unavailable },
        { "504", () => KohaResponses.Status(HttpStatusCode.GatewayTimeout), ListOutcome.Unavailable },
        { "301", () => KohaResponses.Redirect(), ListOutcome.InvalidResponse },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"errors":[]}"""), ListOutcome.InvalidResponse },
        { "404", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Category not found","error_code":"not_found"}"""), ListOutcome.InvalidResponse },
        { "204", () => KohaResponses.Status(HttpStatusCode.NoContent), ListOutcome.InvalidResponse },
        { "200 object", () => KohaResponses.Json(HttpStatusCode.OK, """{"value":"A"}"""), ListOutcome.InvalidResponse },
        { "200 null", () => KohaResponses.Json(HttpStatusCode.OK, "null"), ListOutcome.InvalidResponse },
        { "200 unreadable", () => KohaResponses.Json(HttpStatusCode.OK, "<html></html>", "text/html"), ListOutcome.InvalidResponse },
        { "200 null entry", () => KohaResponses.Json(HttpStatusCode.OK, "[null]"), ListOutcome.InvalidResponse },
        { "entry without code", () => KohaResponses.Json(HttpStatusCode.OK, """[{"description":"Family"}]"""), ListOutcome.InvalidResponse },
        { "entry with code null", () => KohaResponses.Json(HttpStatusCode.OK, """[{"value":null,"description":"Family"}]"""), ListOutcome.InvalidResponse },
        { "entry with empty code", () => KohaResponses.Json(HttpStatusCode.OK, """[{"value":"","description":"Family"}]"""), ListOutcome.InvalidResponse },
        { "entry with code number", () => KohaResponses.Json(HttpStatusCode.OK, """[{"value":5,"description":"Family"}]"""), ListOutcome.InvalidResponse },
        { "code with unpaired surrogate", () => KohaResponses.Json(HttpStatusCode.OK, """[{"value":"F\ud800","description":"Family"}]"""), ListOutcome.InvalidResponse },
        { "description with unpaired surrogate", () => KohaResponses.Json(HttpStatusCode.OK, """[{"value":"FAMILY","description":"\udc00"}]"""), ListOutcome.InvalidResponse },
        { "property name with unpaired surrogate", () => KohaResponses.Json(HttpStatusCode.OK, """[{"value":"FAMILY","d\ud800escription":"x"}]"""), ListOutcome.InvalidResponse },
        { "description with invalid UTF-8", () => KohaResponses.JsonWithInvalidUtf8(HttpStatusCode.OK, """[{"value":"FAMILY","description":"Fa#mily"}]""", "#"), ListOutcome.InvalidResponse },
        { "500 that cannot be read", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"\ud800","e\ud800rror_code":"x"}"""), ListOutcome.Unavailable },
        { "400 that cannot be read", () => KohaResponses.JsonWithInvalidUtf8(HttpStatusCode.BadRequest, """{"error":"#","error_code":"#"}""", "#"), ListOutcome.InvalidResponse },
    };

    [Theory]
    [MemberData(nameof(KohaAnswers))]
    public async Task Behavior_003_15_translates_each_failure_answer_of_koha(
        string name,
        Func<HttpResponseMessage> answer,
        ListOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var result = await ListAsync(host);

        Assert.True(expected == result.Outcome, $"{name}: expected {expected}, got {result.Outcome}.");
        Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task Behavior_003_15_reports_a_connection_failure_as_unavailable()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        var result = await ListAsync(host);

        Assert.Equal(ListOutcome.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task Behavior_003_15_reports_the_deadline_expiring_as_unavailable()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaResponses.Json(HttpStatusCode.OK, "[]");
        });

        var pending = host.Resolve<IListMemberGroupsGateway>().ListMemberGroupsAsync(CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var result = await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
        Assert.Equal(ListOutcome.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task Reports_a_failure_to_get_a_token_as_authentication_failure()
    {
        using var host = new KohaTestHost(oauth: (_, _) => Task.FromResult(
            KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"access_denied"}""", KohaResponses.Utf8WithoutHyphen)));

        var result = await ListAsync(host);

        Assert.Equal(ListOutcome.AuthenticationFailed, result.Outcome);
        Assert.Empty(host.Api.Requests);
    }

    [Fact]
    public async Task Lets_the_callers_cancellation_travel_up_and_logs_no_failure()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaResponses.Json(HttpStatusCode.OK, "[]");
        });
        using var caller = new CancellationTokenSource();

        var pending = host.Resolve<IListMemberGroupsGateway>().ListMemberGroupsAsync(caller.Token);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        await caller.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(
        Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<ListGatewayResult<GroupValue>> ListAsync(KohaTestHost host) =>
        host.Resolve<IListMemberGroupsGateway>()
            .ListMemberGroupsAsync(TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
