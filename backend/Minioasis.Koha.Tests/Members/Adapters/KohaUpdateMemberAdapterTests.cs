using Microsoft.Extensions.Logging;
using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Requests;
using Minioasis.Application.Members.Results;
using Minioasis.Koha.Tests.Members.TestDoubles;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Koha.Tests.Members.Adapters;

public sealed class KohaUpdateMemberAdapterTests
{
    private const string Library = "BRANCH2";

    [Fact]
    public async Task Rule_009_4_reads_the_patron_and_returns_its_category_and_library()
    {
        var patron = KohaMembers.FullPatron(51);
        patron["library_id"] = Library;
        using var host = new KohaTestHost(api: Answer(() => KohaMembers.Patron(patron)));

        var result = await ReadAsync(host, 51);

        Assert.True(result.IsFound);
        Assert.Equal(new StoredMember("M3", Library), result.Member);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/patrons/51"), request.Uri);
        Assert.Null(request.Body);
    }

    [Fact]
    public async Task Rule_009_4_reports_a_404_with_the_error_code_not_found_as_not_found()
    {
        using var host = new KohaTestHost(api: Answer(KohaMembers.PatronNotFound));

        var result = await ReadAsync(host, 51);

        Assert.Equal(GetMemberOutcome.NotFound, result.Outcome);
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    public static TheoryData<string, Func<HttpResponseMessage>, GetMemberOutcome> ReadAnswers => new()
    {
        { "401 twice", () => KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Invalid token"}""", KohaResponses.Utf8WithoutHyphen), GetMemberOutcome.AuthenticationFailed },
        { "403", () => KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"Forbidden"}""", KohaResponses.Utf8WithoutHyphen), GetMemberOutcome.AuthenticationFailed },
        { "429", () => KohaResponses.Status(HttpStatusCode.TooManyRequests), GetMemberOutcome.Unavailable },
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"Something went wrong","error_code":"internal_server_error"}"""), GetMemberOutcome.Unavailable },
        { "503", () => KohaResponses.Json(HttpStatusCode.ServiceUnavailable, """{"error":"Under maintenance"}"""), GetMemberOutcome.Unavailable },
        { "301", () => KohaResponses.Redirect(), GetMemberOutcome.InvalidResponse },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"errors":[]}"""), GetMemberOutcome.InvalidResponse },
        { "404 without error_code", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Not found"}"""), GetMemberOutcome.InvalidResponse },
        { "404 HTML", () => KohaResponses.Json(HttpStatusCode.NotFound, "<html>Page not found</html>", "text/html"), GetMemberOutcome.InvalidResponse },
        { "200 other patron_id", () => KohaMembers.Patron(KohaMembers.FullPatron(52)), GetMemberOutcome.InvalidResponse },
        { "200 category_id missing", () => KohaResponses.Json(HttpStatusCode.OK, """{"patron_id":51,"library_id":"MAIN"}"""), GetMemberOutcome.InvalidResponse },
        { "200 category_id empty", () => KohaResponses.Json(HttpStatusCode.OK, """{"patron_id":51,"category_id":"","library_id":"MAIN"}"""), GetMemberOutcome.InvalidResponse },
        { "200 library_id missing", () => KohaResponses.Json(HttpStatusCode.OK, """{"patron_id":51,"category_id":"M3"}"""), GetMemberOutcome.InvalidResponse },
        { "200 library_id null", () => KohaResponses.Json(HttpStatusCode.OK, """{"patron_id":51,"category_id":"M3","library_id":null}"""), GetMemberOutcome.InvalidResponse },
        { "200 library_id unreadable", () => KohaResponses.Json(HttpStatusCode.OK, """{"patron_id":51,"category_id":"M3","library_id":"\ud800"}"""), GetMemberOutcome.InvalidResponse },
        { "200 array", () => KohaResponses.Json(HttpStatusCode.OK, "[]"), GetMemberOutcome.InvalidResponse },
        { "200 unreadable", () => KohaResponses.Json(HttpStatusCode.OK, "<html>maintenance</html>", "text/html"), GetMemberOutcome.InvalidResponse },
        { "200 empty", () => KohaResponses.Status(HttpStatusCode.OK), GetMemberOutcome.InvalidResponse },
    };

    [Theory]
    [MemberData(nameof(ReadAnswers))]
    public async Task Translates_each_failure_answer_to_the_read_as_brief_003_says(
        string name,
        Func<HttpResponseMessage> answer,
        GetMemberOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var result = await ReadAsync(host, 51);

        Assert.True(expected == result.Outcome, $"{name}: expected {expected}, got {result.Outcome}.");
        var failure = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains("members.update", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Reports_a_connection_failure_of_the_read_as_unavailable()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        var result = await ReadAsync(host, 51);

        Assert.Equal(GetMemberOutcome.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task Reports_the_deadline_expiring_during_the_read_as_unavailable()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaMembers.Patron(KohaMembers.FullPatron(51));
        });

        var pending = host.Resolve<IUpdateMemberGateway>().ReadMemberAsync(KohaMembers.Id(51), CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var result = await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
        Assert.Equal(GetMemberOutcome.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task Rule_009_5_sends_exactly_the_fields_of_the_rule_with_every_field_filled_in()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaMembers.Patron(KohaMembers.FullPatron(51))));

        var outcome = await UpdateAsync(host, KohaMembers.NewMember());

        Assert.Equal(UpdateMemberOutcome.Updated, outcome);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/patrons/51"), request.Uri);
        Assert.Equal("application/json", request.MediaType);
        AssertBody(
            """
            {
              "firstname": "Mei Ling",
              "surname": "Tan",
              "other_name": "陈美玲",
              "date_enrolled": "2026-12-04",
              "expiry_date": "2027-12-04",
              "category_id": "M3",
              "statistics_1": "FAMILY",
              "gender": "F",
              "extended_attributes": [{ "type": "IC", "value": "900101011234" }],
              "phone": "012-345 6789",
              "email": "meiling@example.com",
              "address": "12 Jalan Example",
              "address2": "Taman Example",
              "city": "Kuala Lumpur",
              "state": "Wilayah Persekutuan",
              "postal_code": "50000",
              "country": "Malaysia",
              "staff_notes": "Prefers a phone call.",
              "preferred_name": "Mei Ling",
              "library_id": "BRANCH2"
            }
            """,
            request.Body);
    }

    [Fact]
    public async Task Rule_009_5_sends_each_empty_optional_field_as_null_so_that_koha_clears_it()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Status(HttpStatusCode.OK)));
        var request = KohaMembers.RequiredOnly() with
        {
            Gender = SubmittedField.Of("male"),
        };

        var outcome = await UpdateAsync(host, KohaMembers.NewMember(request));

        Assert.Equal(UpdateMemberOutcome.Updated, outcome);
        var body = Assert.Single(host.Api.Requests).Body;
        AssertBody(
            """
            {
              "firstname": "Mei Ling",
              "surname": "Tan",
              "other_name": null,
              "date_enrolled": "2026-12-04",
              "expiry_date": "2027-12-04",
              "category_id": "M3",
              "statistics_1": "FAMILY",
              "gender": "M",
              "extended_attributes": [{ "type": "IC", "value": "900101011234" }],
              "phone": "012-345 6789",
              "email": null,
              "address": null,
              "address2": null,
              "city": null,
              "state": null,
              "postal_code": null,
              "country": null,
              "staff_notes": null,
              "preferred_name": "Mei Ling",
              "library_id": "BRANCH2"
            }
            """,
            body);
        Assert.Contains("\"email\":null", body, StringComparison.Ordinal);
    }

    public static TheoryData<string, Func<HttpResponseMessage>, UpdateMemberOutcome> UpdateAnswers => new()
    {
        { "200", () => KohaMembers.Patron(KohaMembers.FullPatron(51)), UpdateMemberOutcome.Updated },
        { "200 unreadable", () => KohaResponses.Json(HttpStatusCode.OK, "<html>ok</html>", "text/html"), UpdateMemberOutcome.Updated },
        { "204", () => KohaResponses.Status(HttpStatusCode.NoContent), UpdateMemberOutcome.Updated },
        { "400 attribute_not_unique", KohaMembers.IcNotUnique, UpdateMemberOutcome.IcAlreadyRegistered },
        { "404 not_found", KohaMembers.PatronNotFound, UpdateMemberOutcome.NotFound },
        { "401", () => KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Invalid token"}""", KohaResponses.Utf8WithoutHyphen), UpdateMemberOutcome.AuthenticationFailed },
        { "403", () => KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"Forbidden","required_permissions":{"borrowers":"edit_borrowers"}}""", KohaResponses.Utf8WithoutHyphen), UpdateMemberOutcome.AuthenticationFailed },
        { "429", () => KohaResponses.Status(HttpStatusCode.TooManyRequests), UpdateMemberOutcome.Unavailable },
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"Something went wrong","error_code":"internal_server_error"}"""), UpdateMemberOutcome.Unavailable },
        { "502", () => KohaResponses.Json(HttpStatusCode.BadGateway, "<html>Bad gateway</html>", "text/html"), UpdateMemberOutcome.Unavailable },
        { "503", () => KohaResponses.Json(HttpStatusCode.ServiceUnavailable, """{"error":"Under maintenance"}"""), UpdateMemberOutcome.Unavailable },
        { "201", () => KohaResponses.Status(HttpStatusCode.Created), UpdateMemberOutcome.InvalidResponse },
        { "301", () => KohaResponses.Redirect(), UpdateMemberOutcome.InvalidResponse },
        { "400 without error_code", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"Given category_id does not exist"}"""), UpdateMemberOutcome.InvalidResponse },
        { "400 invalid_attribute_type", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"Tried to use an invalid attribute type. type=IC","error_code":"invalid_attribute_type"}"""), UpdateMemberOutcome.InvalidResponse },
        { "400 errors list", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"errors":[{"message":"Expected string - got null.","path":"/body/surname"}],"status":400}"""), UpdateMemberOutcome.InvalidResponse },
        { "400 HTML", () => KohaResponses.Json(HttpStatusCode.BadRequest, "<html></html>", "text/html"), UpdateMemberOutcome.InvalidResponse },
        { "400 error_code unreadable", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error_code":"attribute_not_unique\ud800"}"""), UpdateMemberOutcome.InvalidResponse },
        { "404 without error_code", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Not found"}"""), UpdateMemberOutcome.InvalidResponse },
        { "404 attribute_not_unique", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error_code":"attribute_not_unique"}"""), UpdateMemberOutcome.InvalidResponse },
        { "409", () => KohaResponses.Json(HttpStatusCode.Conflict, """{"error":"A patron with that userid already exists","conflict":"userid"}"""), UpdateMemberOutcome.InvalidResponse },
    };

    [Theory]
    [MemberData(nameof(UpdateAnswers))]
    public async Task Rule_009_7_translates_each_answer_of_koha_and_sends_the_change_one_time(
        string name,
        Func<HttpResponseMessage> answer,
        UpdateMemberOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var outcome = await UpdateAsync(host, KohaMembers.NewMember());

        Assert.True(expected == outcome, $"{name}: expected {expected}, got {outcome}.");
        Assert.Single(host.Api.Requests);
        var warnings = host.Logs.Entries.Where(entry => entry.Level >= LogLevel.Warning).ToList();
        if (expected is UpdateMemberOutcome.AuthenticationFailed or UpdateMemberOutcome.InvalidResponse or UpdateMemberOutcome.Unavailable)
        {
            Assert.Contains("members.update", Assert.Single(warnings).Message, StringComparison.Ordinal);
        }
        else
        {
            Assert.Empty(warnings);
        }
    }

    [Fact]
    public async Task Logs_the_koha_status_and_error_code_of_a_refused_change()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.BadRequest,
            """{"error":"Tried to use an invalid attribute type. type=IC","error_code":"invalid_attribute_type"}""")));

        await UpdateAsync(host, KohaMembers.NewMember());

        var failure = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Equal("updatePatron", failure.Values["KohaOperation"]);
        Assert.Equal(400, failure.Values["KohaStatus"]);
        Assert.Equal("invalid_attribute_type", failure.Values["KohaErrorCode"]);
    }

    [Fact]
    public async Task Rule_009_6_sends_the_change_one_time_after_a_401_and_the_next_request_gets_a_new_token()
    {
        var issued = 0;
        var answers = new Queue<HttpResponseMessage>(
        [
            KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Invalid token"}""", KohaResponses.Utf8WithoutHyphen),
            KohaMembers.Patron(KohaMembers.FullPatron(51)),
        ]);
        using var host = new KohaTestHost(
            oauth: (_, _) => Task.FromResult(KohaResponses.Token(token: $"token-{Interlocked.Increment(ref issued)}")),
            api: Answer(answers.Dequeue));

        var outcome = await UpdateAsync(host, KohaMembers.NewMember());
        var read = await ReadAsync(host, 51);

        Assert.Equal(UpdateMemberOutcome.AuthenticationFailed, outcome);
        Assert.True(read.IsFound);
        Assert.Equal(2, host.Api.Requests.Count);
        Assert.Equal(HttpMethod.Put, host.Api.Requests[0].Method);
        Assert.Equal("token-1", host.Api.Requests[0].Authorization?.Parameter);
        Assert.Equal(HttpMethod.Get, host.Api.Requests[1].Method);
        Assert.Equal("token-2", host.Api.Requests[1].Authorization?.Parameter);
    }

    [Fact]
    public async Task Rule_009_6_sends_the_change_one_time_after_a_connection_failure()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        var outcome = await UpdateAsync(host, KohaMembers.NewMember());

        Assert.Equal(UpdateMemberOutcome.Unavailable, outcome);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_009_7_reports_a_response_that_is_cut_off_as_unavailable()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.CutOff(HttpStatusCode.OK, """{"patron_id":51,"sur""")));

        var outcome = await UpdateAsync(host, KohaMembers.NewMember());

        Assert.Equal(UpdateMemberOutcome.Unavailable, outcome);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_009_6_sends_the_change_one_time_when_the_deadline_expires()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaResponses.Status(HttpStatusCode.OK);
        });

        var pending = host.Resolve<IUpdateMemberGateway>()
            .UpdateMemberAsync(KohaMembers.Id(51), KohaMembers.NewMember(), Library, CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var outcome = await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
        Assert.Equal(UpdateMemberOutcome.Unavailable, outcome);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Reports_a_failure_to_get_a_token_as_authentication_failure_without_sending_the_change()
    {
        using var host = new KohaTestHost(oauth: (_, _) => Task.FromResult(
            KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"access_denied"}""", KohaResponses.Utf8WithoutHyphen)));

        var outcome = await UpdateAsync(host, KohaMembers.NewMember());

        Assert.Equal(UpdateMemberOutcome.AuthenticationFailed, outcome);
        Assert.Empty(host.Api.Requests);
    }

    [Fact]
    public async Task Lets_the_callers_cancellation_during_the_change_travel_up_and_logs_no_failure()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaResponses.Status(HttpStatusCode.OK);
        });
        using var caller = new CancellationTokenSource();

        var pending = host.Resolve<IUpdateMemberGateway>()
            .UpdateMemberAsync(KohaMembers.Id(51), KohaMembers.NewMember(), Library, caller.Token);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        await caller.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    /// <summary>
    /// Every value of the request and of the record is one that a log line cannot hold by chance
    /// (<see cref="KohaMembers.Distinctive"/>), and each error text of Koha holds the marker <c>Zqx18KohaText</c> and
    /// the IC, as Koha's message about an IC that is not unique does.
    /// </summary>
    [Theory]
    [InlineData(HttpStatusCode.OK, """{"patron_id":51}""")]
    [InlineData(HttpStatusCode.BadRequest, """{"error":"Zqx18KohaText type=IC value=ZQX18IC907315","error_code":"attribute_not_unique"}""")]
    [InlineData(HttpStatusCode.BadRequest, """{"error":"Zqx18KohaText ZQX18IC907315 Zqx18FirstName","error_code":"Zqx18 ZQX18IC907315"}""")]
    [InlineData(HttpStatusCode.NotFound, """{"error":"Zqx18KohaText ZQX18IC907315 not found","error_code":"not_found"}""")]
    [InlineData(HttpStatusCode.InternalServerError, """{"error":"Zqx18KohaText ZQX18IC907315 Zqx18LastName"}""")]
    public async Task Logs_no_field_value_and_no_error_text_of_koha(HttpStatusCode status, string body)
    {
        using var host = new KohaTestHost(api: (request, _) => Task.FromResult(request.Method == HttpMethod.Get
            ? KohaMembers.Patron(KohaMembers.DistinctivePatron(52))
            : KohaResponses.Json(status, body)));
        var gateway = host.Resolve<IUpdateMemberGateway>();

        await gateway.ReadMemberAsync(KohaMembers.Id(51), TestContext.Current.CancellationToken);
        await gateway.UpdateMemberAsync(
            KohaMembers.Id(51),
            KohaMembers.NewMember(KohaMembers.Distinctive()),
            "Zqx18Library",
            TestContext.Current.CancellationToken);

        var text = string.Join('\n', host.Logs.Entries.Select(entry => entry.AllText));
        string[] values =
        [
            .. KohaMembers.DistinctiveValues, "Zqx18KohaText", "Zqx18FirstName", "Zqx18LastName", "Zqx18Library",
            "Zqx18 Mobile 6127", "Zqx18 Note",
        ];
        Assert.All(values, value => Assert.DoesNotContain(value, text, StringComparison.Ordinal));
    }

    /// <summary>
    /// The body has exactly the properties of <paramref name="expected"/>, with the same values; a property that is
    /// <c>null</c> there must be sent as <c>null</c>, not left out.
    /// </summary>
    private static void AssertBody(string expected, string? actual)
    {
        var body = Assert.IsType<JsonObject>(JsonNode.Parse(actual!));
        var wanted = JsonNode.Parse(expected)!.AsObject();
        Assert.Equal(wanted.Select(pair => pair.Key), body.Select(pair => pair.Key));
        Assert.True(JsonNode.DeepEquals(wanted, body), $"The body differs: {actual}");
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(
        Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<StoredMemberGatewayResult> ReadAsync(KohaTestHost host, int id) =>
        host.Resolve<IUpdateMemberGateway>()
            .ReadMemberAsync(KohaMembers.Id(id), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static Task<UpdateMemberOutcome> UpdateAsync(KohaTestHost host, NewMember member) =>
        host.Resolve<IUpdateMemberGateway>()
            .UpdateMemberAsync(KohaMembers.Id(51), member, Library, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
