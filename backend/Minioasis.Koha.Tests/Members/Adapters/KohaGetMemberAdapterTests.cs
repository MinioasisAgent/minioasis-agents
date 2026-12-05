using Microsoft.Extensions.Logging;
using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Members.Results;
using Minioasis.Koha.Tests.Members.TestDoubles;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using Xunit;

namespace Minioasis.Koha.Tests.Members.Adapters;

public sealed class KohaGetMemberAdapterTests
{
    [Fact]
    public async Task Behavior_003_21_returns_each_field_of_the_patron()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaMembers.Patron(KohaMembers.FullPatron(51))));

        var result = await GetAsync(host, 51);

        Assert.True(result.IsFound);
        Assert.Equal(
            new GetMemberResponse(
                "51",
                "123",
                "Mei Ling",
                "Tan",
                "陈美玲",
                "2026-12-04",
                "2027-12-04",
                "M3",
                "FAMILY",
                MemberGender.Female,
                "900101011234",
                "012-345 6789",
                "meiling@example.com",
                "12 Jalan Example",
                "Taman Example",
                "Kuala Lumpur",
                "Wilayah Persekutuan",
                "50000",
                "Malaysia",
                "Prefers a phone call."),
            result.Member);
    }

    [Fact]
    public async Task Behavior_003_21_asks_for_the_patron_with_its_extended_attributes()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaMembers.Patron(KohaMembers.FullPatron(51))));

        await GetAsync(host, 51);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/patrons/51"), request.Uri);
        Assert.Equal(["extended_attributes"], request.Headers.GetValues("x-koha-embed"));
        Assert.Null(request.Body);
        Assert.Equal("Bearer", request.Authorization?.Scheme);
    }

    [Theory]
    [InlineData("M", MemberGender.Male)]
    [InlineData("F", MemberGender.Female)]
    [InlineData("X", null)]
    [InlineData("m", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public async Task Returns_the_gender_male_for_m_female_for_f_and_null_for_every_other_value(
        string? kohaGender,
        MemberGender? expected)
    {
        var patron = KohaMembers.FullPatron(51);
        patron["gender"] = kohaGender;
        using var host = new KohaTestHost(api: Answer(() => KohaMembers.Patron(patron)));

        var result = await GetAsync(host, 51);

        Assert.True(result.IsFound);
        Assert.Equal(expected, result.Member.Gender);
    }

    /// <summary>
    /// A 200 whose text cannot be read is an invalid response, not a field that is <c>null</c>: <c>null</c> would show
    /// staff a dash for text that Koha holds. The escapes stand in the JSON text as written. A property name that cannot
    /// be read stands where the search for a field meets it: System.Text.Json searches an object from its last property.
    /// </summary>
    [Theory]
    [InlineData("firstname escape", "\"firstname\":\"\\ud800\",", false)]
    [InlineData("IC escape", "\"extended_attributes\":[{\"type\":\"IC\",\"value\":\"S12\\ud83d\"}],", false)]
    [InlineData("other_name escape", "\"other_name\":\"\\udc00陈\",", false)]
    [InlineData("property name escape", "\"s\\ud800urnamexx\":\"x\",", false)]
    [InlineData("attribute property name escape", "\"extended_attributes\":[{\"type\":\"IC\",\"value\":\"S1\",\"v\\ud800alue\":\"x\"}],", false)]
    [InlineData("surname invalid UTF-8", "\"surname\":\"T#an\",", true)]
    public async Task Behavior_003_24_reports_a_200_that_cannot_be_read_as_an_invalid_response(
        string name,
        string fields,
        bool invalidUtf8)
    {
        var json = "{" + fields + "\"patron_id\":51,\"cardnumber\":\"123\"}";
        using var host = new KohaTestHost(api: Answer(() => invalidUtf8
            ? KohaResponses.JsonWithInvalidUtf8(HttpStatusCode.OK, json, "#")
            : KohaResponses.Json(HttpStatusCode.OK, json)));

        var result = await GetAsync(host, 51);

        Assert.True(GetMemberOutcome.InvalidResponse == result.Outcome, $"{name}: got {result.Outcome}.");
        var failure = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Equal("koha.invalid_response", failure.Values["ErrorCode"]);
    }

    /// <summary>
    /// The property name that cannot be read stands after <c>error_code</c>, where the search for <c>error_code</c>
    /// meets it first. Koha's answer then cannot be used, so it is an invalid response and not an exception.
    /// </summary>
    [Fact]
    public async Task Reports_a_404_with_a_property_name_that_cannot_be_read_as_an_invalid_response()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.NotFound,
            """{"error_code":"not_found","e\ud800rror":"x"}""")));

        var result = await GetAsync(host, 51);

        Assert.Equal(GetMemberOutcome.InvalidResponse, result.Outcome);
    }

    [Fact]
    public async Task Behavior_003_22_returns_null_for_each_field_that_the_patron_lacks()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaMembers.Patron(new Dictionary<string, object?>
        {
            ["patron_id"] = 51,
            ["cardnumber"] = null,
            ["surname"] = "Tan",
            ["firstname"] = "",
            ["gender"] = "X",
            ["staff_notes"] = "",
            ["email"] = null,
            ["phone"] = 12345,
            ["statistics_1"] = new object[] { "FAMILY" },
            ["date_enrolled"] = "2026-12-04",
            ["expiry_date"] = null,
            ["self_renewal_available"] = 0,
            ["extended_attributes"] = Array.Empty<object>(),
        })));

        var result = await GetAsync(host, 51);

        Assert.True(result.IsFound);
        Assert.Equal(
            new GetMemberResponse(
                "51",
                CardNumber: null,
                FirstName: null,
                LastName: "Tan",
                ChineseName: null,
                DateEnrolled: "2026-12-04",
                ExpiryDate: null,
                MemberTypeId: null,
                GroupId: null,
                Gender: null,
                Ic: null,
                Mobile: null,
                Email: null,
                AddressLine1: null,
                AddressLine2: null,
                City: null,
                State: null,
                Postcode: null,
                Country: null,
                Note: null),
            result.Member);
    }

    [Theory]
    [InlineData("""[{"type":"OTHER","value":"x"},{"type":"IC","value":"S1234567A"},{"type":"IC","value":"T7654321B"}]""", "S1234567A")]
    [InlineData("""[{"type":"OTHER","value":"x"}]""", null)]
    [InlineData("""[{"type":"IC","value":""}]""", null)]
    [InlineData("""[{"type":"IC","value":null}]""", null)]
    [InlineData("""[{"type":"ic","value":"S1234567A"}]""", null)]
    [InlineData("""[]""", null)]
    [InlineData("""null""", null)]
    [InlineData("""{"type":"IC","value":"S1234567A"}""", null)]
    [InlineData("""[null, 5, {"type":"IC","value":"S1234567A"}]""", "S1234567A")]
    public async Task Returns_the_value_of_the_first_extended_attribute_of_the_type_ic(string attributes, string? expected)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(KohaMembers.FullPatron(51));
        json = json.Replace(
            """[{"extended_attribute_id":7,"type":"IC","value":"900101011234"}]""",
            attributes,
            StringComparison.Ordinal);
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, json)));

        var result = await GetAsync(host, 51);

        Assert.True(result.IsFound);
        Assert.Equal(expected, result.Member.Ic);
    }

    [Fact]
    public async Task Returns_a_patron_without_extended_attributes_with_the_ic_null()
    {
        var patron = KohaMembers.FullPatron(51);
        patron.Remove("extended_attributes");
        using var host = new KohaTestHost(api: Answer(() => KohaMembers.Patron(patron)));

        var result = await GetAsync(host, 51);

        Assert.True(result.IsFound);
        Assert.Null(result.Member.Ic);
    }

    [Fact]
    public async Task Behavior_003_23_reports_a_404_with_the_error_code_not_found_as_not_found()
    {
        using var host = new KohaTestHost(api: Answer(KohaMembers.PatronNotFound));

        var result = await GetAsync(host, 51);

        Assert.Equal(GetMemberOutcome.NotFound, result.Outcome);
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    public static TheoryData<string, Func<HttpResponseMessage>, GetMemberOutcome> KohaAnswers => new()
    {
        { "401 twice", () => KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Invalid token"}""", KohaResponses.Utf8WithoutHyphen), GetMemberOutcome.AuthenticationFailed },
        { "403", () => KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"Forbidden"}""", KohaResponses.Utf8WithoutHyphen), GetMemberOutcome.AuthenticationFailed },
        { "429", () => KohaResponses.Status(HttpStatusCode.TooManyRequests), GetMemberOutcome.Unavailable },
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"Something went wrong","error_code":"internal_server_error"}"""), GetMemberOutcome.Unavailable },
        { "503", () => KohaResponses.Json(HttpStatusCode.ServiceUnavailable, """{"error":"Under maintenance"}"""), GetMemberOutcome.Unavailable },
        { "599", () => KohaResponses.Status((HttpStatusCode)599), GetMemberOutcome.Unavailable },
        { "301", () => KohaResponses.Redirect(), GetMemberOutcome.InvalidResponse },
        { "302", () => KohaResponses.Redirect(HttpStatusCode.Found), GetMemberOutcome.InvalidResponse },
        { "204", () => KohaResponses.Status(HttpStatusCode.NoContent), GetMemberOutcome.InvalidResponse },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"errors":[]}"""), GetMemberOutcome.InvalidResponse },
        { "409", () => KohaResponses.Json(HttpStatusCode.Conflict, """{"error":"Conflict"}"""), GetMemberOutcome.InvalidResponse },
        { "600", () => KohaResponses.Status((HttpStatusCode)600), GetMemberOutcome.InvalidResponse },
        { "404 HTML", () => KohaResponses.Json(HttpStatusCode.NotFound, "<html><body>Page not found</body></html>", "text/html; charset=UTF-8"), GetMemberOutcome.InvalidResponse },
        { "404 other error_code", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Gone","error_code":"gone"}"""), GetMemberOutcome.InvalidResponse },
        { "404 error_code number", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error_code":5}"""), GetMemberOutcome.InvalidResponse },
        { "404 empty", () => KohaResponses.Status(HttpStatusCode.NotFound), GetMemberOutcome.InvalidResponse },
        { "404 array", () => KohaResponses.Json(HttpStatusCode.NotFound, """[{"error_code":"not_found"}]"""), GetMemberOutcome.InvalidResponse },
        { "200 other patron_id", () => KohaMembers.Patron(KohaMembers.FullPatron(52)), GetMemberOutcome.InvalidResponse },
        { "200 patron_id missing", () => KohaResponses.Json(HttpStatusCode.OK, """{"surname":"Tan"}"""), GetMemberOutcome.InvalidResponse },
        { "200 patron_id string", () => KohaResponses.Json(HttpStatusCode.OK, """{"patron_id":"51"}"""), GetMemberOutcome.InvalidResponse },
        { "200 patron_id 51.5", () => KohaResponses.Json(HttpStatusCode.OK, """{"patron_id":51.5}"""), GetMemberOutcome.InvalidResponse },
        { "200 array", () => KohaResponses.Json(HttpStatusCode.OK, "[]"), GetMemberOutcome.InvalidResponse },
        { "200 null", () => KohaResponses.Json(HttpStatusCode.OK, "null"), GetMemberOutcome.InvalidResponse },
        { "200 string", () => KohaResponses.Json(HttpStatusCode.OK, "\"patron\""), GetMemberOutcome.InvalidResponse },
        { "200 unreadable", () => KohaResponses.Json(HttpStatusCode.OK, "<html>maintenance</html>", "text/html"), GetMemberOutcome.InvalidResponse },
        { "200 truncated JSON", () => KohaResponses.Json(HttpStatusCode.OK, """{"patron_id":51,"surn"""), GetMemberOutcome.InvalidResponse },
        { "200 empty", () => KohaResponses.Status(HttpStatusCode.OK), GetMemberOutcome.InvalidResponse },
    };

    [Theory]
    [MemberData(nameof(KohaAnswers))]
    public async Task Behavior_003_24_translates_each_failure_answer_of_koha(
        string name,
        Func<HttpResponseMessage> answer,
        GetMemberOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var result = await GetAsync(host, 51);

        Assert.True(expected == result.Outcome, $"{name}: expected {expected}, got {result.Outcome}.");
        Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task Sends_the_get_twice_after_a_401_and_returns_the_patron_read_with_the_new_token()
    {
        var answers = new Queue<HttpResponseMessage>(
        [
            KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Token expired"}""", KohaResponses.Utf8WithoutHyphen),
            KohaMembers.Patron(KohaMembers.FullPatron(51)),
        ]);
        using var host = new KohaTestHost(api: Answer(answers.Dequeue));

        var result = await GetAsync(host, 51);

        Assert.True(result.IsFound);
        Assert.Equal(2, host.Api.Requests.Count);
        Assert.All(host.Api.Requests, request => Assert.Equal(["extended_attributes"], request.Headers.GetValues("x-koha-embed")));
    }

    [Fact]
    public async Task Behavior_003_24_reports_a_connection_failure_as_unavailable()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        var result = await GetAsync(host, 51);

        Assert.Equal(GetMemberOutcome.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task Reports_a_response_that_is_cut_off_as_unavailable()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.CutOff(HttpStatusCode.OK, """{"patron_id":51,"sur""")));

        var result = await GetAsync(host, 51);

        Assert.Equal(GetMemberOutcome.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task Behavior_003_24_reports_the_deadline_expiring_as_unavailable()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaMembers.Patron(KohaMembers.FullPatron(51));
        });

        var pending = host.Resolve<IGetMemberGateway>().GetMemberAsync(KohaMembers.Id(51), CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var result = await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
        Assert.Equal(GetMemberOutcome.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task Reports_a_failure_to_get_a_token_as_authentication_failure()
    {
        using var host = new KohaTestHost(oauth: (_, _) => Task.FromResult(
            KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"access_denied"}""", KohaResponses.Utf8WithoutHyphen)));

        var result = await GetAsync(host, 51);

        Assert.Equal(GetMemberOutcome.AuthenticationFailed, result.Outcome);
        Assert.Empty(host.Api.Requests);
    }

    [Fact]
    public async Task Lets_the_callers_cancellation_travel_up_and_logs_no_failure()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaMembers.Patron(KohaMembers.FullPatron(51));
        });
        using var caller = new CancellationTokenSource();

        var pending = host.Resolve<IGetMemberGateway>().GetMemberAsync(KohaMembers.Id(51), caller.Token);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        await caller.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    /// <summary>
    /// The record holds values that a log line cannot hold by chance (<see cref="KohaMembers.DistinctivePatron"/>), so
    /// that a value which only resembles a field, such as an elapsed time, cannot fail the test.
    /// </summary>
    [Fact]
    public async Task Behavior_003_18_logs_no_value_of_the_record_on_success_or_failure()
    {
        using var found = new KohaTestHost(api: Answer(() => KohaMembers.Patron(KohaMembers.DistinctivePatron(51))));
        using var invalid = new KohaTestHost(api: Answer(() => KohaMembers.Patron(KohaMembers.DistinctivePatron(52))));

        var foundResult = await GetAsync(found, 51);
        var invalidResult = await GetAsync(invalid, 51);

        Assert.True(foundResult.IsFound);
        Assert.Equal(GetMemberOutcome.InvalidResponse, invalidResult.Outcome);
        var text = string.Join('\n', found.Logs.Entries.Concat(invalid.Logs.Entries).Select(entry => entry.AllText));
        var values = KohaMembers.DistinctivePatron(51).Values.OfType<string>().Where(value => value != "F")
            .Concat(KohaMembers.DistinctiveValues);
        Assert.All(values, value => Assert.DoesNotContain(value, text, StringComparison.Ordinal));
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(
        Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<GetMemberGatewayResult> GetAsync(KohaTestHost host, int id) =>
        host.Resolve<IGetMemberGateway>()
            .GetMemberAsync(KohaMembers.Id(id), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
