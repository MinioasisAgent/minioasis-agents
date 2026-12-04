using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Results;
using Minioasis.Koha.Members.Adapters;
using Minioasis.Koha.Tests.Members.TestDoubles;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.Members.Adapters;

/// <summary>
/// The Koha side of the limits of member types: the read of the circulation rules for the list, and the write of
/// the seven rules (brief 004, part 3; behaviors 1, 3, 10, 11, 12, and 15 for the rules).
/// </summary>
public sealed class KohaMemberTypeLimitsAdapterTests
{
    private const string Token = "tok-4b1d7e90c3";

    // ---- The read ----

    [Fact]
    public async Task Reads_the_rules_with_effective_false_without_a_paging_parameter_and_without_a_body()
    {
        using var host = new KohaTestHost(api: Answer(() => RulesAnswer(CirculationRuleJson.Array(CirculationRuleJson.Entry("SPIKE")))));

        await ListAsync(host);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https://koha.test/api/v1/circulation_rules?effective=false", request.Uri.AbsoluteUri);
        Assert.Null(request.Body);
        Assert.Contains(request.Headers.Accept, accept => accept.MediaType == "application/json");
        Assert.Equal("Bearer", request.Authorization?.Scheme);
    }

    [Fact]
    public async Task Returns_the_limits_of_each_member_type_that_has_an_entry_of_its_own()
    {
        using var host = new KohaTestHost(api: Answer(() => RulesAnswer(CirculationRuleJson.Array(
            CirculationRuleJson.DefaultRule(),
            CirculationRuleJson.Entry("SPIKE"),
            CirculationRuleJson.Entry("GOLD", libraryId: "MAIN")))));

        var result = await ListAsync(host);

        Assert.True(result.IsListed);
        var limits = Assert.Single(result.LimitsByCode);
        Assert.Equal("SPIKE", limits.Key);
        Assert.Equal(new StoredMemberTypeLimits(3, 21, 2, 14, 0.5m), limits.Value);
    }

    [Fact]
    public async Task Reads_a_list_whose_content_type_names_a_charset_that_dotnet_does_not_know()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.OK,
            CirculationRuleJson.Array(CirculationRuleJson.Entry("SPIKE")),
            "application/json; charset=unknown-charset")));

        var result = await ListAsync(host);

        Assert.True(result.IsListed);
        Assert.Equal(3, result.LimitsByCode["SPIKE"].BookLimit);
    }

    public static TheoryData<string, Func<HttpResponseMessage>, ListMemberTypeLimitsOutcome> ListAnswers => new()
    {
        { "401 twice", Unauthorized, ListMemberTypeLimitsOutcome.AuthenticationFailed },
        { "403", Forbidden, ListMemberTypeLimitsOutcome.AuthenticationFailed },
        { "429", () => KohaResponses.Status(HttpStatusCode.TooManyRequests), ListMemberTypeLimitsOutcome.Unavailable },
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"Something went wrong","error_code":"internal_server_error"}"""), ListMemberTypeLimitsOutcome.Unavailable },
        { "502", () => KohaResponses.Json(HttpStatusCode.BadGateway, "<html>Bad gateway</html>", "text/html"), ListMemberTypeLimitsOutcome.Unavailable },
        { "503", () => KohaResponses.Json(HttpStatusCode.ServiceUnavailable, """{"error":"Under maintenance"}"""), ListMemberTypeLimitsOutcome.Unavailable },
        { "599", () => KohaResponses.Status((HttpStatusCode)599), ListMemberTypeLimitsOutcome.Unavailable },
        { "201", () => RulesAnswer("[]", HttpStatusCode.Created), ListMemberTypeLimitsOutcome.InvalidResponse },
        { "204", () => KohaResponses.Status(HttpStatusCode.NoContent), ListMemberTypeLimitsOutcome.InvalidResponse },
        { "301", () => Redirect(HttpStatusCode.MovedPermanently), ListMemberTypeLimitsOutcome.InvalidResponse },
        { "302", () => Redirect(HttpStatusCode.Found), ListMemberTypeLimitsOutcome.InvalidResponse },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"Invalid query","error_code":"invalid_query"}"""), ListMemberTypeLimitsOutcome.InvalidResponse },
        { "404", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Not found"}"""), ListMemberTypeLimitsOutcome.InvalidResponse },
        { "409", () => KohaResponses.Json(HttpStatusCode.Conflict, """{"error":"Conflict"}"""), ListMemberTypeLimitsOutcome.InvalidResponse },
        { "600", () => KohaResponses.Status((HttpStatusCode)600), ListMemberTypeLimitsOutcome.InvalidResponse },
        { "200 not an array", () => RulesAnswer("""{"context":{}}"""), ListMemberTypeLimitsOutcome.InvalidResponse },
        { "200 an entry that is not an object", () => RulesAnswer("[1]"), ListMemberTypeLimitsOutcome.InvalidResponse },
        { "200 an entry without context", () => RulesAnswer("""[{"maxissueqty":"3"}]"""), ListMemberTypeLimitsOutcome.InvalidResponse },
        { "200 unreadable", () => KohaResponses.Json(HttpStatusCode.OK, "<html>maintenance</html>", "text/html"), ListMemberTypeLimitsOutcome.InvalidResponse },
        { "200 empty", () => KohaResponses.Status(HttpStatusCode.OK), ListMemberTypeLimitsOutcome.InvalidResponse },
    };

    [Theory]
    [MemberData(nameof(ListAnswers))]
    public async Task Translates_each_answer_to_the_read_into_its_outcome(
        string name,
        Func<HttpResponseMessage> answer,
        ListMemberTypeLimitsOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var result = await ListAsync(host);

        Assert.True(expected == result.Outcome, $"{name}: expected {expected}, got {result.Outcome}.");
        Assert.False(result.IsListed);
    }

    [Fact]
    public async Task Sends_the_read_once_more_with_a_new_token_after_one_401()
    {
        var answers = new Queue<HttpResponseMessage>(
        [
            Unauthorized(),
            RulesAnswer(CirculationRuleJson.Array(CirculationRuleJson.Entry("SPIKE"))),
        ]);
        using var host = new KohaTestHost(api: Answer(answers.Dequeue));

        var result = await ListAsync(host);

        Assert.True(result.IsListed);
        Assert.Equal(2, host.Api.Requests.Count);
        Assert.Equal(2, host.OAuth.Requests.Count);
    }

    [Fact]
    public async Task Reports_a_failure_to_get_a_token_for_the_read_as_authentication_failure_without_calling_koha()
    {
        using var host = new KohaTestHost(oauth: (_, _) => Task.FromResult(Forbidden()));

        var result = await ListAsync(host);

        Assert.Equal(ListMemberTypeLimitsOutcome.AuthenticationFailed, result.Outcome);
        Assert.Empty(host.Api.Requests);
    }

    [Fact]
    public async Task Reports_a_connection_failure_during_the_read_as_unavailable()
    {
        using var host = new KohaTestHost(api: ConnectionFailure);

        var result = await ListAsync(host);

        Assert.Equal(ListMemberTypeLimitsOutcome.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task Reports_a_read_answer_that_is_cut_off_as_unavailable()
    {
        using var host = new KohaTestHost(api: Answer(() => CutOff("""[{"context":{"patron_category_id":"SPI""")));

        var result = await ListAsync(host);

        Assert.Equal(ListMemberTypeLimitsOutcome.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task Reports_the_deadline_expiring_during_the_read_as_unavailable()
    {
        using var host = new KohaTestHost(api: Hang);

        var pending = Adapter(host).ListMemberTypeLimitsAsync(CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var result = await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
        Assert.Equal(ListMemberTypeLimitsOutcome.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task Lets_the_callers_cancellation_of_the_read_travel_up_and_logs_no_failure()
    {
        using var host = new KohaTestHost(api: Hang);
        using var caller = new CancellationTokenSource();

        var pending = Adapter(host).ListMemberTypeLimitsAsync(caller.Token);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        await caller.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Fact]
    public async Task Logs_a_failed_read_with_koha_status_and_without_the_body()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.InternalServerError,
            """{"error":"secret detail","error_code":"internal_server_error"}""")));

        await ListAsync(host);

        var entry = Assert.Single(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
        Assert.Equal(500, entry.Values["StatusCode"]);
        Assert.Equal(ListMemberTypeLimitsOutcome.Unavailable, entry.Values["Outcome"]);
        Assert.DoesNotContain("secret detail", entry.AllText, StringComparison.Ordinal);
    }

    // ---- The write ----

    [Fact]
    public async Task Sends_the_context_and_exactly_the_seven_rules_to_put_circulation_rules()
    {
        using var host = new KohaTestHost(api: Answer(SetAnswer));

        await SetAsync(host, "3BOOKMEMBE", Limits("3", "21", "2", "14", "0.5"));

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Equal("https://koha.test/api/v1/circulation_rules", request.Uri.AbsoluteUri);
        Assert.Equal("application/json", request.MediaType);
        using var body = JsonDocument.Parse(request.Body!);
        var root = body.RootElement;
        Assert.Equal(
            ["chargeperiod", "context", "fine", "issuelength", "lengthunit", "maxissueqty", "renewalperiod", "renewalsallowed"],
            root.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        Assert.Equal(
            ["item_type_id:*", "library_id:*", "patron_category_id:3BOOKMEMBE"],
            root.GetProperty("context").EnumerateObject()
                .Select(property => $"{property.Name}:{property.Value.GetString()}")
                .Order(StringComparer.Ordinal));
        AssertNumber(root, "maxissueqty", 3m);
        AssertNumber(root, "issuelength", 21m);
        AssertNumber(root, "renewalsallowed", 2m);
        AssertNumber(root, "renewalperiod", 14m);
        AssertNumber(root, "fine", 0.5m);
        AssertNumber(root, "chargeperiod", 1m);
        Assert.Equal(JsonValueKind.String, root.GetProperty("lengthunit").ValueKind);
        Assert.Equal("days", root.GetProperty("lengthunit").GetString());
    }

    [Theory]
    [InlineData("1", "1", "0", "1", "0", 1, 1, 0, 1, "0")]
    [InlineData("99", "365", "99", "365", "999.99", 99, 365, 99, 365, "999.99")]
    [InlineData("3e0", "2.1e1", "2.0", "14", "10.500", 3, 21, 2, 14, "10.5")]
    public async Task Sends_each_limit_as_its_exact_value(
        string bookLimit,
        string loanDays,
        string renewals,
        string renewalDays,
        string finePerDay,
        int expectedBookLimit,
        int expectedLoanDays,
        int expectedRenewals,
        int expectedRenewalDays,
        string expectedFine)
    {
        using var host = new KohaTestHost(api: Answer(SetAnswer));

        await SetAsync(host, "GOLD", Limits(bookLimit, loanDays, renewals, renewalDays, finePerDay));

        using var body = JsonDocument.Parse(Assert.Single(host.Api.Requests).Body!);
        var root = body.RootElement;
        AssertNumber(root, "maxissueqty", expectedBookLimit);
        AssertNumber(root, "issuelength", expectedLoanDays);
        AssertNumber(root, "renewalsallowed", expectedRenewals);
        AssertNumber(root, "renewalperiod", expectedRenewalDays);
        AssertNumber(root, "fine", decimal.Parse(expectedFine, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task Reports_a_200_with_a_json_object_as_set()
    {
        using var host = new KohaTestHost(api: Answer(SetAnswer));

        Assert.Equal(SetMemberTypeLimitsOutcome.Set, await SetAsync(host, "GOLD"));
    }

    public static TheoryData<string, Func<HttpResponseMessage>, SetMemberTypeLimitsOutcome> SetAnswers => new()
    {
        { "401", Unauthorized, SetMemberTypeLimitsOutcome.AuthenticationFailed },
        { "403", Forbidden, SetMemberTypeLimitsOutcome.AuthenticationFailed },
        { "429", () => KohaResponses.Status(HttpStatusCode.TooManyRequests), SetMemberTypeLimitsOutcome.Unavailable },
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"Something went wrong","error_code":"internal_server_error"}"""), SetMemberTypeLimitsOutcome.Unavailable },
        { "502", () => KohaResponses.Json(HttpStatusCode.BadGateway, "<html>Bad gateway</html>", "text/html"), SetMemberTypeLimitsOutcome.Unavailable },
        { "503", () => KohaResponses.Json(HttpStatusCode.ServiceUnavailable, """{"error":"Under maintenance"}"""), SetMemberTypeLimitsOutcome.Unavailable },
        { "504", () => KohaResponses.Status(HttpStatusCode.GatewayTimeout), SetMemberTypeLimitsOutcome.Unavailable },
        { "599", () => KohaResponses.Status((HttpStatusCode)599), SetMemberTypeLimitsOutcome.Unavailable },
        { "201", () => KohaResponses.Json(HttpStatusCode.Created, "{}"), SetMemberTypeLimitsOutcome.InvalidResponse },
        { "204", () => KohaResponses.Status(HttpStatusCode.NoContent), SetMemberTypeLimitsOutcome.InvalidResponse },
        { "301", () => Redirect(HttpStatusCode.MovedPermanently), SetMemberTypeLimitsOutcome.InvalidResponse },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"Invalid parameter value","error_code":"invalid_parameter_value"}"""), SetMemberTypeLimitsOutcome.InvalidResponse },
        { "400 without a body", () => KohaResponses.Status(HttpStatusCode.BadRequest), SetMemberTypeLimitsOutcome.InvalidResponse },
        { "404", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Not found"}"""), SetMemberTypeLimitsOutcome.InvalidResponse },
        { "409", () => KohaResponses.Json(HttpStatusCode.Conflict, """{"error":"Conflict"}"""), SetMemberTypeLimitsOutcome.InvalidResponse },
        { "200 an array", () => KohaResponses.Json(HttpStatusCode.OK, "[]"), SetMemberTypeLimitsOutcome.InvalidResponse },
        { "200 null", () => KohaResponses.Json(HttpStatusCode.OK, "null"), SetMemberTypeLimitsOutcome.InvalidResponse },
        { "200 a number", () => KohaResponses.Json(HttpStatusCode.OK, "1"), SetMemberTypeLimitsOutcome.InvalidResponse },
        { "200 a string", () => KohaResponses.Json(HttpStatusCode.OK, "\"ok\""), SetMemberTypeLimitsOutcome.InvalidResponse },
        { "200 unreadable", () => KohaResponses.Json(HttpStatusCode.OK, "<html>maintenance</html>", "text/html"), SetMemberTypeLimitsOutcome.InvalidResponse },
        { "200 truncated JSON", () => KohaResponses.Json(HttpStatusCode.OK, """{"context":"""), SetMemberTypeLimitsOutcome.InvalidResponse },
        { "200 empty", () => KohaResponses.Status(HttpStatusCode.OK), SetMemberTypeLimitsOutcome.InvalidResponse },
    };

    [Theory]
    [MemberData(nameof(SetAnswers))]
    public async Task Translates_each_answer_to_the_write_into_its_outcome(
        string name,
        Func<HttpResponseMessage> answer,
        SetMemberTypeLimitsOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var outcome = await SetAsync(host, "GOLD");

        Assert.True(expected == outcome, $"{name}: expected {expected}, got {outcome}.");
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Reports_a_failure_to_get_a_token_for_the_write_as_authentication_failure_without_sending_it()
    {
        using var host = new KohaTestHost(oauth: (_, _) => Task.FromResult(Forbidden()));

        Assert.Equal(SetMemberTypeLimitsOutcome.AuthenticationFailed, await SetAsync(host, "GOLD"));
        Assert.Empty(host.Api.Requests);
    }

    [Fact]
    public async Task Sends_the_write_exactly_one_time_after_a_401()
    {
        using var host = new KohaTestHost(api: Answer(Unauthorized));

        Assert.Equal(SetMemberTypeLimitsOutcome.AuthenticationFailed, await SetAsync(host, "GOLD"));
        Assert.Single(host.Api.Requests);
        Assert.Single(host.OAuth.Requests);
    }

    [Fact]
    public async Task Sends_the_write_exactly_one_time_after_a_503()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Status(HttpStatusCode.ServiceUnavailable)));

        Assert.Equal(SetMemberTypeLimitsOutcome.Unavailable, await SetAsync(host, "GOLD"));
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Sends_the_write_exactly_one_time_after_a_connection_failure_and_reports_it_as_unavailable()
    {
        using var host = new KohaTestHost(api: ConnectionFailure);

        Assert.Equal(SetMemberTypeLimitsOutcome.Unavailable, await SetAsync(host, "GOLD"));
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Reports_a_write_answer_that_is_cut_off_as_unavailable()
    {
        using var host = new KohaTestHost(api: Answer(() => CutOff("""{"context":{"patron_ca""")));

        Assert.Equal(SetMemberTypeLimitsOutcome.Unavailable, await SetAsync(host, "GOLD"));
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Sends_the_write_exactly_one_time_when_the_deadline_expires_and_reports_it_as_unavailable()
    {
        using var host = new KohaTestHost(api: Hang);

        var pending = Adapter(host).SetMemberTypeLimitsAsync("GOLD", Limits(), CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var outcome = await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
        Assert.Equal(SetMemberTypeLimitsOutcome.Unavailable, outcome);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Lets_the_callers_cancellation_of_the_write_travel_up_and_logs_no_failure()
    {
        using var host = new KohaTestHost(api: Hang);
        using var caller = new CancellationTokenSource();

        var pending = Adapter(host).SetMemberTypeLimitsAsync("GOLD", Limits(), caller.Token);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        await caller.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Fact]
    public async Task Logs_a_failed_write_with_the_code_koha_status_and_error_code_and_without_the_error_text()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.BadRequest,
            """{"error":"secret detail","error_code":"invalid_parameter_value"}""")));

        await SetAsync(host, "GOLD");

        var entry = Assert.Single(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
        Assert.Equal("GOLD", entry.Values["MemberTypeCode"]);
        Assert.Equal(400, entry.Values["StatusCode"]);
        Assert.Equal("invalid_parameter_value", entry.Values["ErrorCode"]);
        Assert.Equal(SetMemberTypeLimitsOutcome.InvalidResponse, entry.Values["Outcome"]);
        Assert.DoesNotContain("secret detail", entry.AllText, StringComparison.Ordinal);
    }

    // ---- Logging, for both ----

    public static TheoryData<string> SecrecyScenarios => [.. SecrecyAnswers.Keys];

    private static readonly Dictionary<string, Func<HttpResponseMessage>> SecrecyAnswers = new()
    {
        ["200"] = () => RulesAnswer("[]"),
        ["401"] = Unauthorized,
        ["403"] = Forbidden,
        ["500"] = () => KohaResponses.Status(HttpStatusCode.InternalServerError),
        ["400"] = () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"x","error_code":"y"}"""),
        ["200 unreadable"] = () => KohaResponses.Json(HttpStatusCode.OK, "<html></html>", "text/html"),
    };

    [Theory]
    [MemberData(nameof(SecrecyScenarios))]
    public async Task No_log_entry_of_the_read_or_the_write_holds_the_token_or_a_credential(string scenario)
    {
        using var host = new KohaTestHost(
            oauth: (_, _) => Task.FromResult(KohaResponses.Token(token: Token)),
            api: Answer(SecrecyAnswers[scenario]));

        await ListAsync(host);
        await SetAsync(host, "GOLD");

        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{KohaTestHost.ClientId}:{KohaTestHost.ClientSecret}"));
        Assert.All(host.Logs.Entries, entry =>
        {
            Assert.DoesNotContain(Token, entry.AllText, StringComparison.Ordinal);
            Assert.DoesNotContain(KohaTestHost.ClientSecret, entry.AllText, StringComparison.Ordinal);
            Assert.DoesNotContain(basic, entry.AllText, StringComparison.Ordinal);
        });
    }

    // ---- Helpers ----

    private static KohaMemberTypeLimitsAdapter Adapter(KohaTestHost host) =>
        ActivatorUtilities.CreateInstance<KohaMemberTypeLimitsAdapter>(host.Services);

    private static Task<ListMemberTypeLimitsGatewayResult> ListAsync(KohaTestHost host) =>
        Adapter(host)
            .ListMemberTypeLimitsAsync(TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static Task<SetMemberTypeLimitsOutcome> SetAsync(KohaTestHost host, string code, MemberTypeLimits? limits = null) =>
        Adapter(host)
            .SetMemberTypeLimitsAsync(code, limits ?? Limits(), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static MemberTypeLimits Limits(
        string bookLimit = "3",
        string loanDays = "21",
        string renewals = "2",
        string renewalDays = "14",
        string finePerDay = "0.5")
    {
        Assert.True(MemberTypeLimits.TryCreate(bookLimit, loanDays, renewals, renewalDays, finePerDay, out var limits, out _));
        return limits;
    }

    private static void AssertNumber(JsonElement root, string rule, decimal expected)
    {
        var value = root.GetProperty(rule);
        Assert.Equal(JsonValueKind.Number, value.ValueKind);
        Assert.Equal(expected, value.GetDecimal());
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(
        Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<HttpResponseMessage> ConnectionFailure(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromException<HttpResponseMessage>(new HttpRequestException(HttpRequestError.ConnectionError, "Connection refused."));

    private static async Task<HttpResponseMessage> Hang(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.Infinite, cancellationToken);
        return KohaResponses.Status(HttpStatusCode.OK);
    }

    private static HttpResponseMessage RulesAnswer(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        KohaResponses.Json(status, json, "application/json;charset=UTF-8");

    /// <summary>The answer of the test Koha to the write: the rule set as a JSON object.</summary>
    private static HttpResponseMessage SetAnswer() =>
        KohaResponses.Json(HttpStatusCode.OK, CirculationRuleJson.Entry("GOLD").ToJsonString());

    private static HttpResponseMessage Unauthorized() =>
        KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Invalid token"}""", KohaResponses.Utf8WithoutHyphen);

    private static HttpResponseMessage Forbidden() =>
        KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"Authorization failure. Missing required permission(s)."}""", KohaResponses.Utf8WithoutHyphen);

    private static HttpResponseMessage Redirect(HttpStatusCode status)
    {
        var response = new HttpResponseMessage(status);
        response.Headers.Location = new Uri("https://koha.test/cgi-bin/koha/mainpage.pl");
        return response;
    }

    private static HttpResponseMessage CutOff(string start)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK);
        response.Content = new StreamContent(new CutOffStream(start));
        return response;
    }

    /// <summary>A body that ends with an I/O error part of the way through, as when the connection drops.</summary>
    private sealed class CutOffStream(string start) : MemoryStream(Encoding.UTF8.GetBytes(start))
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var read = await base.ReadAsync(buffer, cancellationToken);
            return read > 0 ? read : throw new IOException("The response ended prematurely.");
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }
}
