using Microsoft.Extensions.Logging;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Shared.Errors;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.Patrons.Adapters;

/// <summary>
/// The create of the patron category of a new patron type (brief 004, part 3; behaviors 4, 10, 11, and 16 for the
/// create).
/// </summary>
public sealed class KohaAddPatronCategoryAdapterTests
{
    private const string Token = "tok-9a7c2e41d5";

    [Fact]
    public async Task Behavior_004_04_and_brief_030_rule_1_send_post_patron_categories_with_exactly_the_six_fields()
    {
        using var host = new KohaTestHost(api: Answer(() => Created("3BOOKPATRO")));

        await AddAsync(host, "3BOOKPATRO", PatronType("  3-book patron  ", enrolmentFee: "10.50", membershipMonths: "12"));

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https://koha.test/api/v1/patron_categories", request.Uri.AbsoluteUri);
        Assert.Equal("application/json", request.MediaType);
        Assert.Contains(request.Headers.Accept, accept => accept.MediaType == "application/json");
        Assert.Equal("Bearer", request.Authorization?.Scheme);
        using var body = JsonDocument.Parse(request.Body!);
        var root = body.RootElement;
        Assert.Equal(
            ["category_type", "enrolment_fee", "enrolment_period", "name", "no_issues_charge", "patron_category_id"],
            root.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        Assert.Equal("3BOOKPATRO", root.GetProperty("patron_category_id").GetString());
        Assert.Equal("3-book patron", root.GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Number, root.GetProperty("enrolment_fee").ValueKind);
        Assert.Equal(10.5m, root.GetProperty("enrolment_fee").GetDecimal());
        Assert.Equal(JsonValueKind.Number, root.GetProperty("enrolment_period").ValueKind);
        Assert.Equal(12, root.GetProperty("enrolment_period").GetInt32());
        Assert.Equal("A", root.GetProperty("category_type").GetString());
        Assert.Equal(JsonValueKind.Number, root.GetProperty("no_issues_charge").ValueKind);
        Assert.Equal(50, root.GetProperty("no_issues_charge").GetInt32());
    }

    [Fact]
    public async Task Sends_a_fee_of_0_as_the_number_0()
    {
        using var host = new KohaTestHost(api: Answer(() => Created("GOLD")));

        await AddAsync(host, "GOLD", PatronType("Gold", enrolmentFee: "0"));

        using var body = JsonDocument.Parse(Assert.Single(host.Api.Requests).Body!);
        Assert.Equal(JsonValueKind.Number, body.RootElement.GetProperty("enrolment_fee").ValueKind);
        Assert.Equal(0m, body.RootElement.GetProperty("enrolment_fee").GetDecimal());
    }

    [Fact]
    public async Task Behavior_004_04_reports_a_201_whose_patron_category_id_is_the_code_as_written_whatever_else_it_holds()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.Created,
            """{"patron_category_id":"GOLD","name":"Another name","enrolment_fee":"99.000000","category_type":"A"}""")));

        Assert.Equal(PatronTypeWriteOutcome.Written, await AddAsync(host, "GOLD"));
    }

    [Fact]
    public async Task Reads_a_201_longer_than_several_blocks_of_16384_bytes()
    {
        var note = new string('n', 70_000);
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.Created,
            $$"""{"description":"{{note}}","patron_category_id":"GOLD","name":"Gold","default_privacy":"{{note}}"}""")));

        Assert.Equal(PatronTypeWriteOutcome.Written, await AddAsync(host, "GOLD"));
    }

    [Theory]
    [InlineData(@"\ud800")]
    [InlineData(@"GOLD\ud83d")]
    [InlineData(@"\udc00GOLD")]
    public async Task Reports_a_201_whose_patron_category_id_cannot_be_read_as_text_as_an_invalid_response(string unreadable)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.Created,
            $$"""{"patron_category_id":"{{unreadable}}","name":"Gold"}""")));

        Assert.Equal(PatronTypeWriteOutcome.InvalidResponse, await AddAsync(host, "GOLD"));
    }

    [Theory]
    [InlineData(@"\ud800")]
    [InlineData(@"nam\ud800")]
    [InlineData(@"\ud83d\ud83d")]
    public async Task Ignores_a_property_of_a_201_whose_name_cannot_be_read_as_text(string unreadable)
    {
        using var first = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.Created,
            $$"""{"{{unreadable}}":"x","patron_category_id":"GOLD"}""")));
        using var last = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.Created,
            $$"""{"patron_category_id":"GOLD","{{unreadable}}":"x"}""")));
        using var only = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.Created,
            $$"""{"name":"Gold","{{unreadable}}":"GOLD"}""")));

        Assert.Equal(PatronTypeWriteOutcome.Written, await AddAsync(first, "GOLD"));
        Assert.Equal(PatronTypeWriteOutcome.Written, await AddAsync(last, "GOLD"));
        Assert.Equal(PatronTypeWriteOutcome.InvalidResponse, await AddAsync(only, "GOLD"));
    }

    [Theory]
    [InlineData("""{"error":"x","error_code":"\ud800"}""")]
    [InlineData("""{"error":"x","error_code":"already_exists\udc00"}""")]
    [InlineData("""{"error":"x","\ud800":"y"}""")]
    public async Task Translates_a_failed_create_whose_error_code_cannot_be_read_as_text_by_its_status(string body)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.Conflict, body)));

        var outcome = await AddAsync(host, "GOLD");

        Assert.Equal(PatronTypeWriteOutcome.InvalidResponse, outcome);
        var entry = Assert.Single(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
        Assert.Equal(409, entry.Values["KohaStatus"]);
        Assert.Null(entry.Values["KohaErrorCode"]);
    }

    [Fact]
    public async Task Reads_a_201_whose_content_type_names_a_charset_that_dotnet_does_not_know()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.Created,
            """{"patron_category_id":"GOLD"}""",
            "application/json; charset=unknown-charset")));

        Assert.Equal(PatronTypeWriteOutcome.Written, await AddAsync(host, "GOLD"));
    }

    public static TheoryData<string, Func<HttpResponseMessage>, PatronTypeWriteOutcome> Answers => new()
    {
        { "401", Unauthorized, PatronTypeWriteOutcome.AuthenticationFailed },
        { "403", Forbidden, PatronTypeWriteOutcome.AuthenticationFailed },
        { "429", () => KohaResponses.Status(HttpStatusCode.TooManyRequests), PatronTypeWriteOutcome.Unavailable },
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"Something went wrong, check Koha logs for details.","error_code":"internal_server_error"}"""), PatronTypeWriteOutcome.Unavailable },
        { "502", () => KohaResponses.Json(HttpStatusCode.BadGateway, "<html>Bad gateway</html>", "text/html"), PatronTypeWriteOutcome.Unavailable },
        { "503", () => KohaResponses.Json(HttpStatusCode.ServiceUnavailable, """{"error":"Under maintenance"}"""), PatronTypeWriteOutcome.Unavailable },
        { "504", () => KohaResponses.Status(HttpStatusCode.GatewayTimeout), PatronTypeWriteOutcome.Unavailable },
        { "599", () => KohaResponses.Status((HttpStatusCode)599), PatronTypeWriteOutcome.Unavailable },
        { "200", () => KohaResponses.Json(HttpStatusCode.OK, """{"patron_category_id":"GOLD"}"""), PatronTypeWriteOutcome.InvalidResponse },
        { "204", () => KohaResponses.Status(HttpStatusCode.NoContent), PatronTypeWriteOutcome.InvalidResponse },
        { "301", () => Redirect(HttpStatusCode.MovedPermanently), PatronTypeWriteOutcome.InvalidResponse },
        { "302", () => Redirect(HttpStatusCode.Found), PatronTypeWriteOutcome.InvalidResponse },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"errors":[{"message":"Expected string - got null.","path":"/body/name"}],"status":400}"""), PatronTypeWriteOutcome.InvalidResponse },
        { "404", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Not found"}"""), PatronTypeWriteOutcome.InvalidResponse },
        { "409", () => KohaResponses.Json(HttpStatusCode.Conflict, """{"error":"Conflict","error_code":"duplicate"}"""), PatronTypeWriteOutcome.InvalidResponse },
        { "600", () => KohaResponses.Status((HttpStatusCode)600), PatronTypeWriteOutcome.InvalidResponse },
        { "201 another code", () => Created("GOLD2"), PatronTypeWriteOutcome.InvalidResponse },
        { "201 the code in other letter case", () => Created("gold"), PatronTypeWriteOutcome.InvalidResponse },
        { "201 without patron_category_id", () => KohaResponses.Json(HttpStatusCode.Created, """{"name":"Gold"}"""), PatronTypeWriteOutcome.InvalidResponse },
        { "201 patron_category_id a number", () => KohaResponses.Json(HttpStatusCode.Created, """{"patron_category_id":1}"""), PatronTypeWriteOutcome.InvalidResponse },
        { "201 an array", () => KohaResponses.Json(HttpStatusCode.Created, """[{"patron_category_id":"GOLD"}]"""), PatronTypeWriteOutcome.InvalidResponse },
        { "201 null", () => KohaResponses.Json(HttpStatusCode.Created, "null"), PatronTypeWriteOutcome.InvalidResponse },
        { "201 unreadable", () => KohaResponses.Json(HttpStatusCode.Created, "<html>created</html>", "text/html"), PatronTypeWriteOutcome.InvalidResponse },
        { "201 truncated JSON", () => KohaResponses.Json(HttpStatusCode.Created, """{"patron_category_id":"GO"""), PatronTypeWriteOutcome.InvalidResponse },
        { "201 empty", () => KohaResponses.Status(HttpStatusCode.Created), PatronTypeWriteOutcome.InvalidResponse },
    };

    [Theory]
    [MemberData(nameof(Answers))]
    public async Task Behavior_004_10_translates_each_answer_to_the_create_into_its_outcome(
        string name,
        Func<HttpResponseMessage> answer,
        PatronTypeWriteOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var outcome = await AddAsync(host, "GOLD");

        Assert.True(expected == outcome, $"{name}: expected {expected}, got {outcome}.");
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Behavior_004_10_reports_a_failure_to_get_a_token_as_authentication_failure_without_sending_the_create()
    {
        using var host = new KohaTestHost(oauth: (_, _) => Task.FromResult(Forbidden()));

        Assert.Equal(PatronTypeWriteOutcome.AuthenticationFailed, await AddAsync(host, "GOLD"));
        Assert.Empty(host.Api.Requests);
    }

    [Fact]
    public async Task Behavior_004_11_sends_the_create_exactly_one_time_after_a_401_and_discards_the_token()
    {
        var answers = new Queue<HttpResponseMessage>([Unauthorized(), Created("GOLD")]);
        using var host = new KohaTestHost(
            oauth: (_, _) => Task.FromResult(KohaResponses.Token(token: $"tok-{Guid.NewGuid():N}")),
            api: Answer(answers.Dequeue));

        Assert.Equal(PatronTypeWriteOutcome.AuthenticationFailed, await AddAsync(host, "GOLD"));
        Assert.Single(host.Api.Requests);
        Assert.Single(host.OAuth.Requests);

        Assert.Equal(PatronTypeWriteOutcome.Written, await AddAsync(host, "GOLD"));
        Assert.Equal(2, host.OAuth.Requests.Count);
        Assert.NotEqual(host.Api.Requests[0].Authorization?.Parameter, host.Api.Requests[1].Authorization?.Parameter);
    }

    [Fact]
    public async Task Behavior_004_11_sends_the_create_exactly_one_time_after_a_503()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Status(HttpStatusCode.ServiceUnavailable)));

        Assert.Equal(PatronTypeWriteOutcome.Unavailable, await AddAsync(host, "GOLD"));
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Behavior_004_11_sends_the_create_exactly_one_time_after_a_connection_failure()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        Assert.Equal(PatronTypeWriteOutcome.Unavailable, await AddAsync(host, "GOLD"));
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Behavior_004_10_reports_an_answer_to_the_create_that_is_cut_off_as_unavailable()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.CutOff(HttpStatusCode.Created, """{"patron_category_id":"GO""")));

        Assert.Equal(PatronTypeWriteOutcome.Unavailable, await AddAsync(host, "GOLD"));
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Behavior_004_11_sends_the_create_exactly_one_time_when_the_deadline_expires()
    {
        using var host = new KohaTestHost(api: Hang);

        var pending = host.Resolve<IAddPatronCategoryGateway>().AddPatronCategoryAsync("GOLD", PatronType(), CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var outcome = await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
        Assert.Equal(PatronTypeWriteOutcome.Unavailable, outcome);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Lets_the_callers_cancellation_travel_up_and_logs_no_failure()
    {
        using var host = new KohaTestHost(api: Hang);
        using var caller = new CancellationTokenSource();

        var pending = host.Resolve<IAddPatronCategoryGateway>().AddPatronCategoryAsync("GOLD", PatronType(), caller.Token);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        await caller.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Fact]
    public async Task Behavior_004_16_logs_a_failed_create_with_the_code_koha_status_and_error_code_and_without_the_error_text()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.InternalServerError,
            """{"error":"secret detail","error_code":"internal_server_error"}""")));

        await AddAsync(host, "GOLD", PatronType("Secret name"));

        var entry = Assert.Single(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
        Assert.Equal("GOLD", entry.Values["PatronTypeCode"]);
        Assert.Equal(500, entry.Values["KohaStatus"]);
        Assert.Equal("internal_server_error", entry.Values["KohaErrorCode"]);
        Assert.Equal(KohaErrorDefinitions.Unavailable.Code, entry.Values["ErrorCode"]);
        Assert.DoesNotContain("secret detail", entry.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("Secret name", entry.AllText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Leaves_out_an_error_code_that_is_not_one_of_kohas_codes()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.BadRequest,
            """{"error":"x","error_code":"Name 3-book patron\nforged line"}""")));

        await AddAsync(host, "GOLD");

        var entry = Assert.Single(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
        Assert.Null(entry.Values["KohaErrorCode"]);
    }

    public static TheoryData<string> SecrecyScenarios => [.. SecrecyAnswers.Keys];

    private static readonly Dictionary<string, Func<HttpResponseMessage>> SecrecyAnswers = new()
    {
        ["201"] = () => Created("GOLD"),
        ["401"] = Unauthorized,
        ["403"] = Forbidden,
        ["500"] = () => KohaResponses.Status(HttpStatusCode.InternalServerError),
        ["400"] = () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"x","error_code":"y"}"""),
        ["201 unreadable"] = () => KohaResponses.Json(HttpStatusCode.Created, "<html></html>", "text/html"),
    };

    [Theory]
    [MemberData(nameof(SecrecyScenarios))]
    public async Task Behavior_004_16_no_log_entry_of_the_create_holds_the_token_or_a_credential(string scenario)
    {
        using var host = new KohaTestHost(
            oauth: (_, _) => Task.FromResult(KohaResponses.Token(token: Token)),
            api: Answer(SecrecyAnswers[scenario]));

        await AddAsync(host, "GOLD");

        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{KohaTestHost.ClientId}:{KohaTestHost.ClientSecret}"));
        Assert.All(host.Logs.Entries, entry =>
        {
            Assert.DoesNotContain(Token, entry.AllText, StringComparison.Ordinal);
            Assert.DoesNotContain(KohaTestHost.ClientSecret, entry.AllText, StringComparison.Ordinal);
            Assert.DoesNotContain(basic, entry.AllText, StringComparison.Ordinal);
        });
    }

    private static Task<PatronTypeWriteOutcome> AddAsync(KohaTestHost host, string code, NewPatronType? patronType = null) =>
        host.Resolve<IAddPatronCategoryGateway>()
            .AddPatronCategoryAsync(code, patronType ?? PatronType(), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static NewPatronType PatronType(string name = "Gold", string enrolmentFee = "30", string membershipMonths = "12", string deposit = "50")
    {
        Assert.True(NewPatronType.TryCreate(
            new AddPatronTypeRequest(name, "3", enrolmentFee, membershipMonths, "21", "2", "14", "0.5", "5", "3", deposit),
            out var patronType,
            out _));
        return patronType;
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(
        Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    /// <summary>The answer of the test Koha to the create: the new category, with every value that Koha holds.</summary>
    private static HttpResponseMessage Created(string code) =>
        KohaResponses.Json(
            HttpStatusCode.Created,
            $$"""{"patron_category_id":"{{code}}","name":"Gold","category_type":"A","enrolment_fee":"30.000000","enrolment_period":12,"default_privacy":"default"}""",
            "application/json;charset=UTF-8");

    private static async Task<HttpResponseMessage> Hang(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.Infinite, cancellationToken);
        return KohaResponses.Status(HttpStatusCode.OK);
    }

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
}
