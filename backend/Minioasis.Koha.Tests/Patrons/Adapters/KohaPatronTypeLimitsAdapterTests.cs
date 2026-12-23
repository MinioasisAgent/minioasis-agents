using Microsoft.Extensions.Logging;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Koha.Tests.Patrons.TestDoubles;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.Patrons.Adapters;

/// <summary>
/// The Koha side of the limits of patron types: the read of the circulation rules for the list, and the write of
/// the seven rules (brief 004, part 3; behaviors 1, 3, 10, 11, 12, and 15 for the rules).
/// </summary>
public sealed class KohaPatronTypeLimitsAdapterTests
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
    public async Task Returns_the_limits_of_each_patron_type_that_has_an_entry_of_its_own()
    {
        using var host = new KohaTestHost(api: Answer(() => RulesAnswer(CirculationRuleJson.Array(
            CirculationRuleJson.DefaultRule(),
            CirculationRuleJson.Entry("SPIKE"),
            CirculationRuleJson.Entry("GOLD", libraryId: "MAIN")))));

        var result = await ListAsync(host);

        Assert.Equal([new PatronTypeRuleEntry("SPIKE", new StoredPatronTypeLimits(3, 21, 2, 14, 0.5m, 5, 3))], result);
    }

    [Fact]
    public async Task Reads_a_list_whose_content_type_names_a_charset_that_dotnet_does_not_know()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.OK,
            CirculationRuleJson.Array(CirculationRuleJson.Entry("SPIKE")),
            "application/json; charset=unknown-charset")));

        var result = await ListAsync(host);

        Assert.Equal(3, Assert.Single(result).Limits.BookLimit);
    }

    [Fact]
    public async Task Reads_a_list_longer_than_several_blocks_of_16384_bytes()
    {
        var entries = Enumerable.Range(0, 300).Select(index =>
        {
            var entry = CirculationRuleJson.Entry($"C{index:000}");
            entry["note"] = new string('n', 300);
            return (System.Text.Json.Nodes.JsonNode?)entry;
        }).ToArray();
        entries[299]!["maxissueqty"] = "7";
        var json = CirculationRuleJson.Array(entries);
        using var host = new KohaTestHost(api: Answer(() => RulesAnswer(json)));

        var result = await ListAsync(host);

        Assert.True(json.Length > 4 * 16_384);
        Assert.Equal(300, result.Count);
        Assert.Equal(new StoredPatronTypeLimits(3, 21, 2, 14, 0.5m, 5, 3), result.Single(entry => entry.Code == "C000").Limits);
        Assert.Equal(7, result.Single(entry => entry.Code == "C299").Limits.BookLimit);
    }

    /// <summary>The answers that the adapter cannot use: one status of the shared translation, and each answer that only this adapter judges.</summary>
    public static TheoryData<string, Func<HttpResponseMessage>, string> ListAnswers => new()
    {
        { "401 twice", Unauthorized, "koha.authentication_failed" },
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"Something went wrong","error_code":"internal_server_error"}"""), "koha.unavailable" },
        { "201", () => RulesAnswer("[]", HttpStatusCode.Created), "koha.invalid_response" },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"Invalid query","error_code":"invalid_query"}"""), "koha.invalid_response" },
        { "404", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Not found"}"""), "koha.invalid_response" },
        { "409", () => KohaResponses.Json(HttpStatusCode.Conflict, """{"error":"Conflict"}"""), "koha.invalid_response" },
        { "200 not an array", () => RulesAnswer("""{"context":{}}"""), "koha.invalid_response" },
        { "200 an entry that is not an object", () => RulesAnswer("[1]"), "koha.invalid_response" },
        { "200 an entry without context", () => RulesAnswer("""[{"maxissueqty":"3"}]"""), "koha.invalid_response" },
        { "200 unreadable", () => KohaResponses.Json(HttpStatusCode.OK, "<html>maintenance</html>", "text/html"), "koha.invalid_response" },
        { "200 empty", () => KohaResponses.Status(HttpStatusCode.OK), "koha.invalid_response" },
    };

    [Theory]
    [MemberData(nameof(ListAnswers))]
    public async Task Translates_each_answer_to_the_read_into_its_failure(
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => ListAsync(host));

        Assert.True(code == failure.Failure.Code, $"{name}: expected {code}, got {failure.Failure.Code}.");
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

        Assert.Equal(2, host.Api.Requests.Count);
        Assert.Equal(2, host.OAuth.Requests.Count);
    }

    [Fact]
    public async Task Logs_a_failed_read_with_koha_status_and_without_the_body()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.InternalServerError,
            """{"error":"secret detail","error_code":"internal_server_error"}""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => ListAsync(host));

        var entry = Assert.Single(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
        Assert.Contains("answered with status 500", entry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret detail", failure.Message, StringComparison.Ordinal);
        Assert.Equal(KohaErrorDefinitions.Unavailable.Code, entry.Values["ErrorCode"]);
        Assert.DoesNotContain("secret detail", entry.AllText, StringComparison.Ordinal);
    }

    // ---- The write ----

    [Fact]
    public async Task Sends_the_context_and_exactly_the_eleven_rules_to_put_circulation_rules()
    {
        using var host = new KohaTestHost(api: Answer(SetAnswer));

        await SetAsync(host, "3BOOKPATRO", Limits("3", "21", "2", "14", "0.5", "5", "3"));

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Equal("https://koha.test/api/v1/circulation_rules", request.Uri.AbsoluteUri);
        Assert.Equal("application/json", request.MediaType);
        using var body = JsonDocument.Parse(request.Body!);
        var root = body.RootElement;
        Assert.Equal(
            ["cap_fine_to_replacement_price", "chargeperiod", "context", "fine", "holds_pickup_period", "issuelength", "lengthunit", "maxissueqty", "overduefinescap", "renewalperiod", "renewalsallowed", "reservesallowed"],
            root.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        Assert.Equal(
            ["item_type_id:*", "library_id:*", "patron_category_id:3BOOKPATRO"],
            root.GetProperty("context").EnumerateObject()
                .Select(property => $"{property.Name}:{property.Value.GetString()}")
                .Order(StringComparer.Ordinal));
        AssertNumber(root, "maxissueqty", 3m);
        AssertNumber(root, "issuelength", 21m);
        AssertNumber(root, "renewalsallowed", 2m);
        AssertNumber(root, "renewalperiod", 14m);
        AssertNumber(root, "fine", 0.5m);
        AssertNumber(root, "chargeperiod", 1m);
        AssertNumber(root, "reservesallowed", 5m);
        AssertNumber(root, "holds_pickup_period", 3m);
        Assert.Equal(JsonValueKind.String, root.GetProperty("lengthunit").ValueKind);
        Assert.Equal("days", root.GetProperty("lengthunit").GetString());
    }

    [Theory]
    [InlineData("0", "0", "0", "0", "0", 0, 0, 0, 0, "0")]
    [InlineData("1", "1", "0", "1", "0", 1, 1, 0, 1, "0")]
    [InlineData("99", "365", "99", "365", "999.99", 99, 365, 99, 365, "999.99")]
    [InlineData("3.0", "21", "2.0", "14", "10.500", 3, 21, 2, 14, "10.5")]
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
    public async Task Rule_023_10_sends_pickup_days_of_0_as_holds_pickup_period_0()
    {
        using var host = new KohaTestHost(api: Answer(SetAnswer));

        await SetAsync(host, "GOLD", Limits(pickupDays: "0"));

        using var body = JsonDocument.Parse(Assert.Single(host.Api.Requests).Body!);
        AssertNumber(body.RootElement, "holds_pickup_period", 0m);
    }

    [Theory]
    [InlineData("16.67")]
    [InlineData("20")]
    [InlineData("0.34")]
    public async Task Rule_051_2_sends_the_fine_cap_as_overduefinescap_with_its_exact_value(string fineCap)
    {
        using var host = new KohaTestHost(api: Answer(SetAnswer));

        await SetAsync(host, "GOLD", fineCap: Number(fineCap));

        using var body = JsonDocument.Parse(Assert.Single(host.Api.Requests).Body!);
        AssertNumber(body.RootElement, "overduefinescap", Number(fineCap));
    }

    [Fact]
    public async Task Rule_051_2_sends_overduefinescap_as_json_null_when_the_type_has_no_cap()
    {
        using var host = new KohaTestHost(api: Answer(SetAnswer));

        await SetAsync(host, "GOLD", fineCap: null);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Put, request.Method);
        using var body = JsonDocument.Parse(request.Body!);
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("overduefinescap").ValueKind);
        AssertNumber(body.RootElement, "maxissueqty", 3m);
    }

    /// <summary>
    /// Brief 051, rule 2: the price limit is sent as <c>cap_fine_to_replacement_price</c>, exactly the number 1 when it is
    /// on (a type without a cap) and exactly the number 0 when it is off (a type with a cap), in the same one request.
    /// </summary>
    [Theory]
    [InlineData(null, true, "1")]
    [InlineData("16.67", false, "0")]
    public async Task Rule_051_2_sends_the_price_limit_as_cap_fine_to_replacement_price_1_or_0(
        string? fineCap,
        bool fineStopsAtPrice,
        string expected)
    {
        using var host = new KohaTestHost(api: Answer(SetAnswer));

        await SetAsync(host, "GOLD", fineCap: fineCap is null ? null : Number(fineCap), fineStopsAtPrice: fineStopsAtPrice);

        using var body = JsonDocument.Parse(Assert.Single(host.Api.Requests).Body!);
        var value = body.RootElement.GetProperty("cap_fine_to_replacement_price");
        Assert.Equal(JsonValueKind.Number, value.ValueKind);
        Assert.Equal(expected, value.GetRawText());
    }

    [Fact]
    public async Task Reports_a_200_with_a_json_object_as_set()
    {
        using var host = new KohaTestHost(api: Answer(SetAnswer));

        await SetAsync(host, "GOLD");
    }

    [Fact]
    public async Task Reports_a_200_with_a_json_object_longer_than_several_blocks_of_16384_bytes_as_set()
    {
        var json = $$$"""{"context":{"patron_category_id":"GOLD","library_id":"*","item_type_id":"*"},"note":"{{{new string('n', 70_000)}}}","rules":{"maxissueqty":"3"}}""";
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, json)));

        await SetAsync(host, "GOLD");
    }

    [Fact]
    public async Task Reports_a_200_with_a_json_object_that_holds_a_text_that_cannot_be_read_as_text_as_set()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.OK,
            """{"context":{"patron_category_id":"\ud800"},"\udc00":"x"}""")));

        await SetAsync(host, "GOLD");
    }

    [Fact]
    public async Task Translates_a_failed_write_whose_error_code_cannot_be_read_as_text_by_its_status()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.ServiceUnavailable,
            """{"error":"\ud800","error_code":"\ud800"}""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => SetAsync(host, "GOLD"));

        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
        var entry = Assert.Single(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
        Assert.EndsWith("answered with status 503.", entry.Message, StringComparison.Ordinal);
    }

    /// <summary>The answers that the adapter cannot use: one status of the shared translation, and each answer that only this adapter judges.</summary>
    public static TheoryData<string, Func<HttpResponseMessage>, string> SetAnswers => new()
    {
        { "401", Unauthorized, "koha.authentication_failed" },
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"Something went wrong","error_code":"internal_server_error"}"""), "koha.unavailable" },
        { "201", () => KohaResponses.Json(HttpStatusCode.Created, "{}"), "koha.invalid_response" },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"Invalid parameter value","error_code":"invalid_parameter_value"}"""), "koha.invalid_response" },
        { "400 without a body", () => KohaResponses.Status(HttpStatusCode.BadRequest), "koha.invalid_response" },
        { "404", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Not found"}"""), "koha.invalid_response" },
        { "409", () => KohaResponses.Json(HttpStatusCode.Conflict, """{"error":"Conflict"}"""), "koha.invalid_response" },
        { "200 an array", () => KohaResponses.Json(HttpStatusCode.OK, "[]"), "koha.invalid_response" },
        { "200 null", () => KohaResponses.Json(HttpStatusCode.OK, "null"), "koha.invalid_response" },
        { "200 a number", () => KohaResponses.Json(HttpStatusCode.OK, "1"), "koha.invalid_response" },
        { "200 a string", () => KohaResponses.Json(HttpStatusCode.OK, "\"ok\""), "koha.invalid_response" },
        { "200 unreadable", () => KohaResponses.Json(HttpStatusCode.OK, "<html>maintenance</html>", "text/html"), "koha.invalid_response" },
        { "200 truncated JSON", () => KohaResponses.Json(HttpStatusCode.OK, """{"context":"""), "koha.invalid_response" },
        { "200 empty", () => KohaResponses.Status(HttpStatusCode.OK), "koha.invalid_response" },
    };

    [Theory]
    [MemberData(nameof(SetAnswers))]
    public async Task Translates_each_answer_to_the_write_into_its_failure(
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => SetAsync(host, "GOLD"));

        Assert.True(code == failure.Failure.Code, $"{name}: expected {code}, got {failure.Failure.Code}.");
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Behavior_004_11_sends_the_write_exactly_one_time_after_a_401_and_discards_the_token()
    {
        var answers = new Queue<HttpResponseMessage>([Unauthorized(), SetAnswer()]);
        using var host = new KohaTestHost(
            oauth: (_, _) => Task.FromResult(KohaResponses.Token(token: $"tok-{Guid.NewGuid():N}")),
            api: Answer(answers.Dequeue));

        Assert.Same(KohaErrorDefinitions.AuthenticationFailed, (await Assert.ThrowsAsync<KohaFailedException>(() => SetAsync(host, "GOLD"))).Failure);
        Assert.Single(host.Api.Requests);
        Assert.Single(host.OAuth.Requests);

        await SetAsync(host, "GOLD");
        Assert.Equal(2, host.OAuth.Requests.Count);
        Assert.NotEqual(host.Api.Requests[0].Authorization?.Parameter, host.Api.Requests[1].Authorization?.Parameter);
    }

    [Fact]
    public async Task Sends_the_write_exactly_one_time_after_a_503()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Status(HttpStatusCode.ServiceUnavailable)));

        Assert.Same(KohaErrorDefinitions.Unavailable, (await Assert.ThrowsAsync<KohaFailedException>(() => SetAsync(host, "GOLD"))).Failure);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Sends_the_write_exactly_one_time_after_a_connection_failure_and_reports_it_as_unavailable()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        Assert.Same(KohaErrorDefinitions.Unavailable, (await Assert.ThrowsAsync<KohaFailedException>(() => SetAsync(host, "GOLD"))).Failure);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Reports_a_write_answer_that_is_cut_off_as_unavailable()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.CutOff(HttpStatusCode.OK, """{"context":{"patron_ca""")));

        Assert.Same(KohaErrorDefinitions.Unavailable, (await Assert.ThrowsAsync<KohaFailedException>(() => SetAsync(host, "GOLD"))).Failure);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Sends_the_write_exactly_one_time_when_the_deadline_expires_and_reports_it_as_unavailable()
    {
        using var host = new KohaTestHost(api: Hang);

        var pending = host.Resolve<ISetPatronTypeLimitsGateway>().SetPatronTypeLimitsAsync("GOLD", Limits(), null, true, CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Logs_a_failed_write_with_the_code_koha_status_and_error_code_and_without_the_error_text()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.BadRequest,
            """{"error":"secret detail","error_code":"invalid_parameter_value"}""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => SetAsync(host, "GOLD"));

        var entry = Assert.Single(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
        Assert.Contains("patron type GOLD answered with status 400 and error_code invalid_parameter_value.", entry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret detail", failure.Message, StringComparison.Ordinal);
        Assert.Equal(KohaErrorDefinitions.InvalidResponse.Code, entry.Values["ErrorCode"]);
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

        var readFailure = await Record.ExceptionAsync(() => ListAsync(host));
        var writeFailure = await Record.ExceptionAsync(() => SetAsync(host, "GOLD"));

        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{KohaTestHost.ClientId}:{KohaTestHost.ClientSecret}"));
        Assert.All(host.Logs.Entries, entry =>
        {
            Assert.DoesNotContain(Token, entry.AllText, StringComparison.Ordinal);
            Assert.DoesNotContain(KohaTestHost.ClientSecret, entry.AllText, StringComparison.Ordinal);
            Assert.DoesNotContain(basic, entry.AllText, StringComparison.Ordinal);
        });
        Assert.DoesNotContain(Token, $"{readFailure?.Message} {writeFailure?.Message}", StringComparison.Ordinal);
    }

    // ---- Helpers ----

    private static Task<IReadOnlyList<PatronTypeRuleEntry>> ListAsync(KohaTestHost host) =>
        host.Resolve<IListPatronTypeLimitsGateway>()
            .ListPatronTypeLimitsAsync(TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static Task SetAsync(
        KohaTestHost host,
        string code,
        PatronTypeLimits? limits = null,
        decimal? fineCap = 16.67m,
        bool fineStopsAtPrice = false) =>
        host.Resolve<ISetPatronTypeLimitsGateway>()
            .SetPatronTypeLimitsAsync(code, limits ?? Limits(), fineCap, fineStopsAtPrice, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static PatronTypeLimits Limits(
        string bookLimit = "3",
        string loanDays = "21",
        string renewals = "2",
        string renewalDays = "14",
        string finePerDay = "0.5",
        string reservationsAllowed = "5",
        string pickupDays = "3")
    {
        Assert.True(PatronTypeLimits.TryCreate(
            Number(bookLimit),
            Number(loanDays),
            Number(renewals),
            Number(renewalDays),
            Number(finePerDay),
            Number(reservationsAllowed),
            Number(pickupDays),
            out var limits,
            out _));
        return limits;
    }

    private static decimal Number(string literal) => decimal.Parse(literal, CultureInfo.InvariantCulture);

    private static void AssertNumber(JsonElement root, string rule, decimal expected)
    {
        var value = root.GetProperty(rule);
        Assert.Equal(JsonValueKind.Number, value.ValueKind);
        Assert.Equal(expected, value.GetDecimal());
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(
        Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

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
}
