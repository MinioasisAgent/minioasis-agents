using Microsoft.Extensions.Logging;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Shared.Requests;
using Minioasis.Koha.Tests.Patrons.TestDoubles;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Koha.Tests.Patrons.Adapters;

public sealed class KohaUpdatePatronAdapterTests
{
    private const string Library = "BRANCH2";

    /// <summary>
    /// A stored record whose values all differ from those of the request: an old IC, and attributes of the types of
    /// briefs 029 and 030, one of them repeated.
    /// </summary>
    private static readonly StoredPatron Stored = new(
        "OLDTYPE",
        Library,
        "2020-01-01",
        "2020-12-30",
        "FAMILY",
        [
            new PatronAttribute("NEXT_TYPE", "M5 2021-01-01"),
            new PatronAttribute("IC", "OLD900101"),
            new PatronAttribute("DEFERRED", "17"),
            new PatronAttribute("DEFERRED", "18"),
            new PatronAttribute("TERMINATED", "2026-11-01 rules"),
        ]);

    [Fact]
    public async Task Rule_009_4_and_028_4_read_the_patron_with_its_attributes_and_return_what_the_edit_sends_back()
    {
        var patron = KohaPatrons.FullPatron(51);
        patron["library_id"] = Library;
        patron["extended_attributes"] = new object[]
        {
            new Dictionary<string, object?> { ["extended_attribute_id"] = 7, ["type"] = "IC", ["value"] = "900101011234" },
            new Dictionary<string, object?> { ["extended_attribute_id"] = 8, ["type"] = "DEFERRED", ["value"] = "17" },
        };
        using var host = new KohaTestHost(api: Answer(() => KohaPatrons.Patron(patron)));

        var result = await ReadAsync(host, 51);

        Assert.True(result.IsFound);
        Assert.Equal(
            ("M3", Library, "2026-12-04", "2027-12-04", "FAMILY"),
            (result.Patron.CategoryCode, result.Patron.LibraryCode, result.Patron.DateEnrolled, result.Patron.ExpiryDate, result.Patron.Group));
        Assert.Equal([new PatronAttribute("IC", "900101011234"), new PatronAttribute("DEFERRED", "17")], result.Patron.Attributes);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/patrons/51"), request.Uri);
        Assert.Equal(["extended_attributes"], request.Headers.GetValues("x-koha-embed"));
        Assert.Null(request.Body);
    }

    [Fact]
    public async Task Rule_028_4_reads_dates_and_a_group_that_koha_holds_as_null_as_null()
    {
        var patron = KohaPatrons.FullPatron(51);
        patron["date_enrolled"] = null;
        patron["expiry_date"] = null;
        patron["statistics_1"] = null;
        patron["extended_attributes"] = Array.Empty<object>();
        using var host = new KohaTestHost(api: Answer(() => KohaPatrons.Patron(patron)));

        var result = await ReadAsync(host, 51);

        Assert.True(result.IsFound);
        Assert.Equal((null, null, null), (result.Patron.DateEnrolled, result.Patron.ExpiryDate, result.Patron.Group));
        Assert.Empty(result.Patron.Attributes);
    }

    public static TheoryData<string, string, object?> UnreadableStoredValues => new()
    {
        { "date_enrolled missing", "date_enrolled", Missing },
        { "expiry_date a number", "expiry_date", 20271204 },
        { "statistics_1 missing", "statistics_1", Missing },
        { "extended_attributes missing", "extended_attributes", Missing },
        { "extended_attributes not an array", "extended_attributes", "IC" },
        { "attribute not an object", "extended_attributes", new object[] { "IC" } },
        { "attribute without a type", "extended_attributes", new object[] { new Dictionary<string, object?> { ["value"] = "1" } } },
        { "attribute value null", "extended_attributes", new object[] { new Dictionary<string, object?> { ["type"] = "DEFERRED", ["value"] = null } } },
    };

    /// <summary>A value that cannot be sent back unchanged makes the read an invalid response, so nothing is written.</summary>
    [Theory]
    [MemberData(nameof(UnreadableStoredValues))]
    public async Task Rule_028_4_reports_a_stored_value_that_cannot_be_sent_back_unchanged_as_an_invalid_response(
        string name,
        string field,
        object? value)
    {
        var patron = KohaPatrons.FullPatron(51);
        if (ReferenceEquals(value, Missing))
        {
            patron.Remove(field);
        }
        else
        {
            patron[field] = value;
        }

        using var host = new KohaTestHost(api: Answer(() => KohaPatrons.Patron(patron)));

        var result = await ReadAsync(host, 51);

        Assert.True(result.Outcome == GetPatronOutcome.InvalidResponse, $"{name}: got {result.Outcome}.");
    }

    [Fact]
    public async Task Rule_009_4_reports_a_404_with_the_error_code_not_found_as_not_found()
    {
        using var host = new KohaTestHost(api: Answer(KohaPatrons.PatronNotFound));

        var result = await ReadAsync(host, 51);

        Assert.Equal(GetPatronOutcome.NotFound, result.Outcome);
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    public static TheoryData<string, Func<HttpResponseMessage>, GetPatronOutcome> ReadAnswers => new()
    {
        { "401 twice", () => KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Invalid token"}""", KohaResponses.Utf8WithoutHyphen), GetPatronOutcome.AuthenticationFailed },
        { "403", () => KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"Forbidden"}""", KohaResponses.Utf8WithoutHyphen), GetPatronOutcome.AuthenticationFailed },
        { "429", () => KohaResponses.Status(HttpStatusCode.TooManyRequests), GetPatronOutcome.Unavailable },
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"Something went wrong","error_code":"internal_server_error"}"""), GetPatronOutcome.Unavailable },
        { "503", () => KohaResponses.Json(HttpStatusCode.ServiceUnavailable, """{"error":"Under maintenance"}"""), GetPatronOutcome.Unavailable },
        { "301", () => KohaResponses.Redirect(), GetPatronOutcome.InvalidResponse },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"errors":[]}"""), GetPatronOutcome.InvalidResponse },
        { "404 without error_code", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Not found"}"""), GetPatronOutcome.InvalidResponse },
        { "404 HTML", () => KohaResponses.Json(HttpStatusCode.NotFound, "<html>Page not found</html>", "text/html"), GetPatronOutcome.InvalidResponse },
        { "200 other patron_id", () => KohaPatrons.Patron(KohaPatrons.FullPatron(52)), GetPatronOutcome.InvalidResponse },
        { "200 category_id missing", () => KohaResponses.Json(HttpStatusCode.OK, """{"patron_id":51,"library_id":"MAIN"}"""), GetPatronOutcome.InvalidResponse },
        { "200 category_id empty", () => KohaResponses.Json(HttpStatusCode.OK, """{"patron_id":51,"category_id":"","library_id":"MAIN"}"""), GetPatronOutcome.InvalidResponse },
        { "200 library_id missing", () => KohaResponses.Json(HttpStatusCode.OK, """{"patron_id":51,"category_id":"M3"}"""), GetPatronOutcome.InvalidResponse },
        { "200 library_id null", () => KohaResponses.Json(HttpStatusCode.OK, """{"patron_id":51,"category_id":"M3","library_id":null}"""), GetPatronOutcome.InvalidResponse },
        { "200 library_id unreadable", () => KohaResponses.Json(HttpStatusCode.OK, """{"patron_id":51,"category_id":"M3","library_id":"\ud800"}"""), GetPatronOutcome.InvalidResponse },
        { "200 array", () => KohaResponses.Json(HttpStatusCode.OK, "[]"), GetPatronOutcome.InvalidResponse },
        { "200 unreadable", () => KohaResponses.Json(HttpStatusCode.OK, "<html>maintenance</html>", "text/html"), GetPatronOutcome.InvalidResponse },
        { "200 empty", () => KohaResponses.Status(HttpStatusCode.OK), GetPatronOutcome.InvalidResponse },
    };

    [Theory]
    [MemberData(nameof(ReadAnswers))]
    public async Task Translates_each_failure_answer_to_the_read_as_brief_003_says(
        string name,
        Func<HttpResponseMessage> answer,
        GetPatronOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var result = await ReadAsync(host, 51);

        Assert.True(expected == result.Outcome, $"{name}: expected {expected}, got {result.Outcome}.");
        var failure = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains("patrons.update", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Reports_a_connection_failure_of_the_read_as_unavailable()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        var result = await ReadAsync(host, 51);

        Assert.Equal(GetPatronOutcome.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task Reports_the_deadline_expiring_during_the_read_as_unavailable()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaPatrons.Patron(KohaPatrons.FullPatron(51));
        });

        var pending = host.Resolve<IUpdatePatronGateway>().ReadPatronAsync(KohaPatrons.Id(51), CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var result = await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
        Assert.Equal(GetPatronOutcome.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task Rule_009_5_and_028_4_send_the_fields_of_the_request_and_the_stored_values_unchanged()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaPatrons.Patron(KohaPatrons.FullPatron(51))));

        var outcome = await UpdateAsync(host, KohaPatrons.Details());

        Assert.Equal(UpdatePatronOutcome.Updated, outcome);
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
              "date_enrolled": "2020-01-01",
              "expiry_date": "2020-12-30",
              "category_id": "OLDTYPE",
              "statistics_1": "FAMILY",
              "gender": "F",
              "extended_attributes": [
                { "type": "NEXT_TYPE", "value": "M5 2021-01-01" },
                { "type": "DEFERRED", "value": "17" },
                { "type": "DEFERRED", "value": "18" },
                { "type": "TERMINATED", "value": "2026-11-01 rules" },
                { "type": "IC", "value": "900101011234" }
              ],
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
        var request = KohaPatrons.RequiredOnly() with
        {
            Gender = SubmittedField.Of("male"),
        };

        var stored = new StoredPatron("M3", Library, null, null, null, []);

        var outcome = await UpdateAsync(host, KohaPatrons.Details(request), stored);

        Assert.Equal(UpdatePatronOutcome.Updated, outcome);
        var body = Assert.Single(host.Api.Requests).Body;
        AssertBody(
            """
            {
              "firstname": "Mei Ling",
              "surname": "Tan",
              "other_name": null,
              "date_enrolled": null,
              "expiry_date": null,
              "category_id": "M3",
              "statistics_1": null,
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

    public static TheoryData<string, Func<HttpResponseMessage>, UpdatePatronOutcome> UpdateAnswers => new()
    {
        { "200", () => KohaPatrons.Patron(KohaPatrons.FullPatron(51)), UpdatePatronOutcome.Updated },
        { "200 unreadable", () => KohaResponses.Json(HttpStatusCode.OK, "<html>ok</html>", "text/html"), UpdatePatronOutcome.Updated },
        { "204", () => KohaResponses.Status(HttpStatusCode.NoContent), UpdatePatronOutcome.Updated },
        { "400 attribute_not_unique", KohaPatrons.IcNotUnique, UpdatePatronOutcome.IcAlreadyRegistered },
        { "404 not_found", KohaPatrons.PatronNotFound, UpdatePatronOutcome.NotFound },
        { "401", () => KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Invalid token"}""", KohaResponses.Utf8WithoutHyphen), UpdatePatronOutcome.AuthenticationFailed },
        { "403", () => KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"Forbidden","required_permissions":{"borrowers":"edit_borrowers"}}""", KohaResponses.Utf8WithoutHyphen), UpdatePatronOutcome.AuthenticationFailed },
        { "429", () => KohaResponses.Status(HttpStatusCode.TooManyRequests), UpdatePatronOutcome.Unavailable },
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"Something went wrong","error_code":"internal_server_error"}"""), UpdatePatronOutcome.Unavailable },
        { "502", () => KohaResponses.Json(HttpStatusCode.BadGateway, "<html>Bad gateway</html>", "text/html"), UpdatePatronOutcome.Unavailable },
        { "503", () => KohaResponses.Json(HttpStatusCode.ServiceUnavailable, """{"error":"Under maintenance"}"""), UpdatePatronOutcome.Unavailable },
        { "201", () => KohaResponses.Status(HttpStatusCode.Created), UpdatePatronOutcome.InvalidResponse },
        { "301", () => KohaResponses.Redirect(), UpdatePatronOutcome.InvalidResponse },
        { "400 without error_code", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"Given category_id does not exist"}"""), UpdatePatronOutcome.InvalidResponse },
        { "400 invalid_attribute_type", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"Tried to use an invalid attribute type. type=IC","error_code":"invalid_attribute_type"}"""), UpdatePatronOutcome.InvalidResponse },
        { "400 errors list", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"errors":[{"message":"Expected string - got null.","path":"/body/surname"}],"status":400}"""), UpdatePatronOutcome.InvalidResponse },
        { "400 HTML", () => KohaResponses.Json(HttpStatusCode.BadRequest, "<html></html>", "text/html"), UpdatePatronOutcome.InvalidResponse },
        { "400 error_code unreadable", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error_code":"attribute_not_unique\ud800"}"""), UpdatePatronOutcome.InvalidResponse },
        { "404 without error_code", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Not found"}"""), UpdatePatronOutcome.InvalidResponse },
        { "404 attribute_not_unique", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error_code":"attribute_not_unique"}"""), UpdatePatronOutcome.InvalidResponse },
        { "409", () => KohaResponses.Json(HttpStatusCode.Conflict, """{"error":"A patron with that userid already exists","conflict":"userid"}"""), UpdatePatronOutcome.InvalidResponse },
    };

    [Theory]
    [MemberData(nameof(UpdateAnswers))]
    public async Task Rule_009_7_translates_each_answer_of_koha_and_sends_the_change_one_time(
        string name,
        Func<HttpResponseMessage> answer,
        UpdatePatronOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var outcome = await UpdateAsync(host, KohaPatrons.Details());

        Assert.True(expected == outcome, $"{name}: expected {expected}, got {outcome}.");
        Assert.Single(host.Api.Requests);
        var warnings = host.Logs.Entries.Where(entry => entry.Level >= LogLevel.Warning).ToList();
        if (expected is UpdatePatronOutcome.AuthenticationFailed or UpdatePatronOutcome.InvalidResponse or UpdatePatronOutcome.Unavailable)
        {
            Assert.Contains("patrons.update", Assert.Single(warnings).Message, StringComparison.Ordinal);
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

        await UpdateAsync(host, KohaPatrons.Details());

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
            KohaPatrons.Patron(KohaPatrons.FullPatron(51)),
        ]);
        using var host = new KohaTestHost(
            oauth: (_, _) => Task.FromResult(KohaResponses.Token(token: $"token-{Interlocked.Increment(ref issued)}")),
            api: Answer(answers.Dequeue));

        var outcome = await UpdateAsync(host, KohaPatrons.Details());
        var read = await ReadAsync(host, 51);

        Assert.Equal(UpdatePatronOutcome.AuthenticationFailed, outcome);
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

        var outcome = await UpdateAsync(host, KohaPatrons.Details());

        Assert.Equal(UpdatePatronOutcome.Unavailable, outcome);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_009_7_reports_a_response_that_is_cut_off_as_unavailable()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.CutOff(HttpStatusCode.OK, """{"patron_id":51,"sur""")));

        var outcome = await UpdateAsync(host, KohaPatrons.Details());

        Assert.Equal(UpdatePatronOutcome.Unavailable, outcome);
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

        var pending = host.Resolve<IUpdatePatronGateway>()
            .UpdatePatronAsync(KohaPatrons.Id(51), KohaPatrons.Details(), Stored, CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var outcome = await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
        Assert.Equal(UpdatePatronOutcome.Unavailable, outcome);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Reports_a_failure_to_get_a_token_as_authentication_failure_without_sending_the_change()
    {
        using var host = new KohaTestHost(oauth: (_, _) => Task.FromResult(
            KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"access_denied"}""", KohaResponses.Utf8WithoutHyphen)));

        var outcome = await UpdateAsync(host, KohaPatrons.Details());

        Assert.Equal(UpdatePatronOutcome.AuthenticationFailed, outcome);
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

        var pending = host.Resolve<IUpdatePatronGateway>()
            .UpdatePatronAsync(KohaPatrons.Id(51), KohaPatrons.Details(), Stored, caller.Token);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        await caller.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    /// <summary>
    /// Every value of the request and of the record is one that a log line cannot hold by chance
    /// (<see cref="KohaPatrons.Distinctive"/>), and each error text of Koha holds the marker <c>Zqx18KohaText</c> and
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
            ? KohaPatrons.Patron(KohaPatrons.DistinctivePatron(52))
            : KohaResponses.Json(status, body)));
        var gateway = host.Resolve<IUpdatePatronGateway>();

        await gateway.ReadPatronAsync(KohaPatrons.Id(51), TestContext.Current.CancellationToken);
        await gateway.UpdatePatronAsync(
            KohaPatrons.Id(51),
            KohaPatrons.Details(KohaPatrons.Distinctive()),
            new StoredPatron("Zqx18Type", "Zqx18Library", "1987-03-29", "2093-11-17", "Zqx18Group", [new PatronAttribute("DEFERRED", "Zqx18Deferred")]),
            TestContext.Current.CancellationToken);

        var text = string.Join('\n', host.Logs.Entries.Select(entry => entry.AllText));
        string[] values =
        [
            .. KohaPatrons.DistinctiveValues, "Zqx18KohaText", "Zqx18FirstName", "Zqx18LastName", "Zqx18Library",
            "Zqx18Group", "Zqx18Deferred",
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

    /// <summary>Marks a property that the answer leaves out.</summary>
    private static readonly object Missing = new();

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(
        Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<StoredPatronGatewayResult> ReadAsync(KohaTestHost host, int id) =>
        host.Resolve<IUpdatePatronGateway>()
            .ReadPatronAsync(KohaPatrons.Id(id), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static Task<UpdatePatronOutcome> UpdateAsync(KohaTestHost host, PatronDetails details, StoredPatron? stored = null) =>
        host.Resolve<IUpdatePatronGateway>()
            .UpdatePatronAsync(KohaPatrons.Id(51), details, stored ?? Stored, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
