using Microsoft.Extensions.Logging;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.Results;
using Minioasis.Koha.Tests.Patrons.TestDoubles;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using Xunit;

namespace Minioasis.Koha.Tests.Patrons.Adapters;

public sealed class KohaGetPatronAdapterTests
{
    [Fact]
    public async Task Behavior_003_21_returns_each_field_of_the_patron()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaPatrons.Patron(KohaPatrons.FullPatron(51))));

        var result = await GetAsync(host, 51);

        Assert.True(result.IsFound);
        Assert.Equal(
            new GetPatronResponse(
                "51",
                "123",
                "Mei Ling",
                "Tan",
                "陈美玲",
                "2026-12-04",
                "2027-12-04",
                "M3",
                PatronGender.Female,
                "900101011234",
                "012-345 6789",
                "meiling@example.com",
                "12 Jalan Example",
                "Taman Example",
                "Kuala Lumpur",
                "Wilayah Persekutuan",
                "50000",
                "Malaysia",
                "Prefers a phone call.",
                Expired: false),
            result.Patron! with
            {
                Deferrals = null
            });
        Assert.Empty(result.Patron.Deferrals!);
    }

    [Fact]
    public async Task Step_034_6_the_last_change_is_kohas_updated_on_at_kohas_offset()
    {
        var patron = KohaPatrons.FullPatron(51);
        patron["updated_on"] = "2026-12-12T09:41:27+08:00";
        using var host = new KohaTestHost(api: Answer(() => KohaPatrons.Patron(patron)));

        var result = await GetAsync(host, 51);

        Assert.Equal(new DateTimeOffset(2026, 12, 12, 9, 41, 27, TimeSpan.FromHours(8)), result.Patron!.LastModified);
        Assert.Equal(TimeSpan.FromHours(8), result.Patron.LastModified!.Value.Offset);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("2026-12-12 09:41:27")]
    [InlineData("soon")]
    public async Task Step_034_6_an_updated_on_that_is_missing_or_not_a_date_time_with_an_offset_is_no_last_change(string? updatedOn)
    {
        var patron = KohaPatrons.FullPatron(51);
        patron["updated_on"] = updatedOn;
        using var host = new KohaTestHost(api: Answer(() => KohaPatrons.Patron(patron)));

        var result = await GetAsync(host, 51);

        Assert.True(result.IsFound);
        Assert.Null(result.Patron.LastModified);
    }

    [Fact]
    public async Task Behavior_003_21_asks_for_the_patron_with_its_extended_attributes()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaPatrons.Patron(KohaPatrons.FullPatron(51))));

        await GetAsync(host, 51);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/patrons/51"), request.Uri);
        Assert.Equal(["extended_attributes"], request.Headers.GetValues("x-koha-embed"));
        Assert.Null(request.Body);
        Assert.Equal("Bearer", request.Authorization?.Scheme);
    }

    /// <summary>
    /// Brief 017, rule 1: the value is Koha's own <c>expired</c>, whatever the expiry date says. Koha computes it from
    /// the expiry date itself, so the first two cases can only come from a test double; they show that Minioasis does
    /// not compute it again.
    /// </summary>
    [Theory]
    [InlineData("2020-01-01", false)]
    [InlineData("2099-12-31", true)]
    [InlineData(null, true)]
    [InlineData("2020-01-01", true)]
    [InlineData("2099-12-31", false)]
    public async Task Rule_017_1_returns_kohas_own_expired_value_and_never_one_computed_from_the_expiry_date(
        string? expiryDate,
        bool kohaExpired)
    {
        var patron = KohaPatrons.FullPatron(51);
        patron["expiry_date"] = expiryDate;
        patron["expired"] = kohaExpired;
        using var host = new KohaTestHost(api: Answer(() => KohaPatrons.Patron(patron)));

        var result = await GetAsync(host, 51);

        Assert.True(result.IsFound);
        Assert.Equal(kohaExpired, result.Patron.Expired);
        Assert.Equal(expiryDate, result.Patron.ExpiryDate);
    }


    [Theory]
    [InlineData("M", PatronGender.Male)]
    [InlineData("F", PatronGender.Female)]
    [InlineData("X", null)]
    [InlineData("m", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public async Task Returns_the_gender_male_for_m_female_for_f_and_null_for_every_other_value(
        string? kohaGender,
        PatronGender? expected)
    {
        var patron = KohaPatrons.FullPatron(51);
        patron["gender"] = kohaGender;
        using var host = new KohaTestHost(api: Answer(() => KohaPatrons.Patron(patron)));

        var result = await GetAsync(host, 51);

        Assert.True(result.IsFound);
        Assert.Equal(expected, result.Patron.Gender);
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

        Assert.True(GetPatronOutcome.InvalidResponse == result.Outcome, $"{name}: got {result.Outcome}.");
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

        Assert.Equal(GetPatronOutcome.InvalidResponse, result.Outcome);
    }

    [Fact]
    public async Task Behavior_003_22_returns_null_for_each_field_that_the_patron_lacks()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaPatrons.Patron(new Dictionary<string, object?>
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
            ["expired"] = false,
            ["self_renewal_available"] = 0,
            ["extended_attributes"] = Array.Empty<object>(),
        })));

        var result = await GetAsync(host, 51);

        Assert.True(result.IsFound);
        Assert.Equal(
            new GetPatronResponse(
                "51",
                CardNumber: null,
                FirstName: null,
                LastName: "Tan",
                ChineseName: null,
                DateEnrolled: "2026-12-04",
                ExpiryDate: null,
                PatronTypeId: null,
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
                Note: null,
                Expired: false),
            result.Patron! with
            {
                Deferrals = null
            });
        Assert.Empty(result.Patron.Deferrals!);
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
        var json = System.Text.Json.JsonSerializer.Serialize(KohaPatrons.FullPatron(51));
        json = json.Replace(
            """[{"extended_attribute_id":7,"type":"IC","value":"900101011234"}]""",
            attributes,
            StringComparison.Ordinal);
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, json)));

        var result = await GetAsync(host, 51);

        Assert.True(result.IsFound);
        Assert.Equal(expected, result.Patron.Ic);
    }

    [Fact]
    public async Task Returns_a_patron_without_extended_attributes_with_the_ic_null()
    {
        var patron = KohaPatrons.FullPatron(51);
        patron.Remove("extended_attributes");
        using var host = new KohaTestHost(api: Answer(() => KohaPatrons.Patron(patron)));

        var result = await GetAsync(host, 51);

        Assert.True(result.IsFound);
        Assert.Null(result.Patron.Ic);
    }

    [Fact]
    public async Task Behavior_003_23_reports_a_404_with_the_error_code_not_found_as_not_found()
    {
        using var host = new KohaTestHost(api: Answer(KohaPatrons.PatronNotFound));

        var result = await GetAsync(host, 51);

        Assert.Equal(GetPatronOutcome.NotFound, result.Outcome);
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    public static TheoryData<string, Func<HttpResponseMessage>, GetPatronOutcome> KohaAnswers => new()
    {
        { "401 twice", () => KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Invalid token"}""", KohaResponses.Utf8WithoutHyphen), GetPatronOutcome.AuthenticationFailed },
        { "403", () => KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"Forbidden"}""", KohaResponses.Utf8WithoutHyphen), GetPatronOutcome.AuthenticationFailed },
        { "429", () => KohaResponses.Status(HttpStatusCode.TooManyRequests), GetPatronOutcome.Unavailable },
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"Something went wrong","error_code":"internal_server_error"}"""), GetPatronOutcome.Unavailable },
        { "503", () => KohaResponses.Json(HttpStatusCode.ServiceUnavailable, """{"error":"Under maintenance"}"""), GetPatronOutcome.Unavailable },
        { "599", () => KohaResponses.Status((HttpStatusCode)599), GetPatronOutcome.Unavailable },
        { "301", () => KohaResponses.Redirect(), GetPatronOutcome.InvalidResponse },
        { "302", () => KohaResponses.Redirect(HttpStatusCode.Found), GetPatronOutcome.InvalidResponse },
        { "204", () => KohaResponses.Status(HttpStatusCode.NoContent), GetPatronOutcome.InvalidResponse },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"errors":[]}"""), GetPatronOutcome.InvalidResponse },
        { "409", () => KohaResponses.Json(HttpStatusCode.Conflict, """{"error":"Conflict"}"""), GetPatronOutcome.InvalidResponse },
        { "600", () => KohaResponses.Status((HttpStatusCode)600), GetPatronOutcome.InvalidResponse },
        { "404 HTML", () => KohaResponses.Json(HttpStatusCode.NotFound, "<html><body>Page not found</body></html>", "text/html; charset=UTF-8"), GetPatronOutcome.InvalidResponse },
        { "404 other error_code", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Gone","error_code":"gone"}"""), GetPatronOutcome.InvalidResponse },
        { "404 error_code number", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error_code":5}"""), GetPatronOutcome.InvalidResponse },
        { "404 empty", () => KohaResponses.Status(HttpStatusCode.NotFound), GetPatronOutcome.InvalidResponse },
        { "404 array", () => KohaResponses.Json(HttpStatusCode.NotFound, """[{"error_code":"not_found"}]"""), GetPatronOutcome.InvalidResponse },
        { "200 other patron_id", () => KohaPatrons.Patron(KohaPatrons.FullPatron(52)), GetPatronOutcome.InvalidResponse },
        { "200 patron_id missing", () => KohaResponses.Json(HttpStatusCode.OK, """{"surname":"Tan"}"""), GetPatronOutcome.InvalidResponse },
        { "200 patron_id string", () => KohaResponses.Json(HttpStatusCode.OK, """{"patron_id":"51"}"""), GetPatronOutcome.InvalidResponse },
        { "200 patron_id 51.5", () => KohaResponses.Json(HttpStatusCode.OK, """{"patron_id":51.5}"""), GetPatronOutcome.InvalidResponse },
        { "200 array", () => KohaResponses.Json(HttpStatusCode.OK, "[]"), GetPatronOutcome.InvalidResponse },
        { "200 null", () => KohaResponses.Json(HttpStatusCode.OK, "null"), GetPatronOutcome.InvalidResponse },
        { "200 string", () => KohaResponses.Json(HttpStatusCode.OK, "\"patron\""), GetPatronOutcome.InvalidResponse },
        { "200 unreadable", () => KohaResponses.Json(HttpStatusCode.OK, "<html>maintenance</html>", "text/html"), GetPatronOutcome.InvalidResponse },
        { "200 truncated JSON", () => KohaResponses.Json(HttpStatusCode.OK, """{"patron_id":51,"surn"""), GetPatronOutcome.InvalidResponse },
        { "200 empty", () => KohaResponses.Status(HttpStatusCode.OK), GetPatronOutcome.InvalidResponse },
        { "200 expired missing", () => KohaResponses.Json(HttpStatusCode.OK, """{"patron_id":51,"surname":"Tan"}"""), GetPatronOutcome.InvalidResponse },
        { "200 expired null", () => KohaResponses.Json(HttpStatusCode.OK, """{"patron_id":51,"expired":null}"""), GetPatronOutcome.InvalidResponse },
        { "200 expired number", () => KohaResponses.Json(HttpStatusCode.OK, """{"patron_id":51,"expired":1}"""), GetPatronOutcome.InvalidResponse },
        { "200 expired string", () => KohaResponses.Json(HttpStatusCode.OK, """{"patron_id":51,"expired":"false"}"""), GetPatronOutcome.InvalidResponse },
    };

    [Theory]
    [MemberData(nameof(KohaAnswers))]
    public async Task Behavior_003_24_translates_each_failure_answer_of_koha(
        string name,
        Func<HttpResponseMessage> answer,
        GetPatronOutcome expected)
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
            KohaPatrons.Patron(KohaPatrons.FullPatron(51)),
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

        Assert.Equal(GetPatronOutcome.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task Reports_a_response_that_is_cut_off_as_unavailable()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.CutOff(HttpStatusCode.OK, """{"patron_id":51,"sur""")));

        var result = await GetAsync(host, 51);

        Assert.Equal(GetPatronOutcome.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task Behavior_003_24_reports_the_deadline_expiring_as_unavailable()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaPatrons.Patron(KohaPatrons.FullPatron(51));
        });

        var pending = host.Resolve<IGetPatronGateway>().GetPatronAsync(KohaPatrons.Id(51), CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var result = await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
        Assert.Equal(GetPatronOutcome.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task Reports_a_failure_to_get_a_token_as_authentication_failure()
    {
        using var host = new KohaTestHost(oauth: (_, _) => Task.FromResult(
            KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"access_denied"}""", KohaResponses.Utf8WithoutHyphen)));

        var result = await GetAsync(host, 51);

        Assert.Equal(GetPatronOutcome.AuthenticationFailed, result.Outcome);
        Assert.Empty(host.Api.Requests);
    }

    [Fact]
    public async Task Lets_the_callers_cancellation_travel_up_and_logs_no_failure()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaPatrons.Patron(KohaPatrons.FullPatron(51));
        });
        using var caller = new CancellationTokenSource();

        var pending = host.Resolve<IGetPatronGateway>().GetPatronAsync(KohaPatrons.Id(51), caller.Token);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        await caller.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    /// <summary>
    /// The record holds values that a log line cannot hold by chance (<see cref="KohaPatrons.DistinctivePatron"/>), so
    /// that a value which only resembles a field, such as an elapsed time, cannot fail the test.
    /// </summary>
    [Fact]
    public async Task Behavior_003_18_logs_no_value_of_the_record_on_success_or_failure()
    {
        using var found = new KohaTestHost(api: Answer(() => KohaPatrons.Patron(KohaPatrons.DistinctivePatron(51))));
        using var invalid = new KohaTestHost(api: Answer(() => KohaPatrons.Patron(KohaPatrons.DistinctivePatron(52))));

        var foundResult = await GetAsync(found, 51);
        var invalidResult = await GetAsync(invalid, 51);

        Assert.True(foundResult.IsFound);
        Assert.Equal(GetPatronOutcome.InvalidResponse, invalidResult.Outcome);
        var text = string.Join('\n', found.Logs.Entries.Concat(invalid.Logs.Entries).Select(entry => entry.AllText));
        var values = KohaPatrons.DistinctivePatron(51).Values.OfType<string>().Where(value => value != "F")
            .Concat(KohaPatrons.DistinctiveValues);
        Assert.All(values, value => Assert.DoesNotContain(value, text, StringComparison.Ordinal));
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(
        Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    [Fact]
    public async Task Rule_029_9_passes_on_the_booked_type_of_the_attribute_next_type()
    {
        var patron = KohaPatrons.FullPatron(51);
        patron["extended_attributes"] = new object[]
        {
            new Dictionary<string, object?> { ["extended_attribute_id"] = 998, ["type"] = "NEXT_TYPE", ["value"] = "SILVER 2027-12-05" },
        };
        using var host = new KohaTestHost(api: Answer(() => KohaPatrons.Patron(patron)));

        var result = await GetAsync(host, 51);

        Assert.Equal(("SILVER", new DateOnly(2027, 12, 5)), (result.Patron!.NextPatronTypeId, result.Patron.NextPatronTypeFrom));
    }

    [Theory]
    [InlineData("SILVER")]
    [InlineData("SILVER 5/12/2027")]
    [InlineData(" 2027-12-05")]
    public async Task Rule_029_9_a_booking_that_cannot_be_read_is_shown_as_none_and_the_record_is_still_shown(string value)
    {
        var patron = KohaPatrons.FullPatron(51);
        patron["extended_attributes"] = new object[]
        {
            new Dictionary<string, object?> { ["extended_attribute_id"] = 998, ["type"] = "NEXT_TYPE", ["value"] = value },
        };
        using var host = new KohaTestHost(api: Answer(() => KohaPatrons.Patron(patron)));

        var result = await GetAsync(host, 51);

        Assert.True(result.IsFound);
        Assert.Equal((null, null), (result.Patron.NextPatronTypeId, result.Patron.NextPatronTypeFrom));
    }

    [Fact]
    public async Task Brief_030_passes_on_the_termination_and_each_deferral_with_its_attribute_number()
    {
        var patron = KohaPatrons.FullPatron(51);
        patron["extended_attributes"] = new object[]
        {
            new Dictionary<string, object?> { ["extended_attribute_id"] = 990, ["type"] = "TERMINATED", ["value"] = "2027-02-01 withdrawn" },
            new Dictionary<string, object?> { ["extended_attribute_id"] = 991, ["type"] = "DEFERRED", ["value"] = "153" },
            new Dictionary<string, object?> { ["extended_attribute_id"] = 992, ["type"] = "DEFERRED", ["value"] = "154" },
            new Dictionary<string, object?> { ["extended_attribute_id"] = 993, ["type"] = "DEFERRED", ["value"] = "not a charge" },
        };
        using var host = new KohaTestHost(api: Answer(() => KohaPatrons.Patron(patron)));

        var result = await GetAsync(host, 51);

        Assert.Equal(new PatronTermination(new DateOnly(2027, 2, 1), TerminationReason.DepositWithdrawn), result.Patron!.Termination);
        Assert.Equal([new PatronDeferral(991, 153), new PatronDeferral(992, 154)], result.Patron.Deferrals!);
    }

    [Theory]
    [InlineData("2027-02-01 rules", 2027, TerminationReason.RulesBroken)]
    [InlineData("2027-02-01", null, null)]
    [InlineData("left", null, null)]
    public async Task Brief_030_a_termination_whose_value_cannot_be_read_still_marks_the_patron_terminated(
        string value,
        int? year,
        TerminationReason? reason)
    {
        var patron = KohaPatrons.FullPatron(51);
        patron["extended_attributes"] = new object[]
        {
            new Dictionary<string, object?> { ["extended_attribute_id"] = 990, ["type"] = "TERMINATED", ["value"] = value },
        };
        using var host = new KohaTestHost(api: Answer(() => KohaPatrons.Patron(patron)));

        var result = await GetAsync(host, 51);

        var termination = result.Patron!.Termination!;
        Assert.Equal(year, termination.On?.Year);
        Assert.Equal(reason, termination.Reason);
    }

    private static Task<GetPatronGatewayResult> GetAsync(KohaTestHost host, int id) =>
        host.Resolve<IGetPatronGateway>()
            .GetPatronAsync(KohaPatrons.Id(id), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
