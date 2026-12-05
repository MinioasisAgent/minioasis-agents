using Microsoft.Extensions.Logging;
using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Requests;
using Minioasis.Application.Members.Results;
using Minioasis.Application.Members.UseCases;
using Minioasis.Koha.Tests.Members.TestDoubles;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Xunit;

namespace Minioasis.Koha.Tests.Members.Adapters;

public sealed partial class KohaAddMemberAdapterTests
{
    private static readonly string[] MappedFields =
    [
        "firstname", "surname", "other_name", "date_enrolled", "expiry_date", "category_id", "statistics_1", "gender",
        "extended_attributes", "phone", "email", "address", "address2", "city", "state", "postal_code", "country",
        "staff_notes", "library_id", "userid",
    ];

    private static readonly string[] OptionalFields =
    [
        "other_name", "email", "address", "address2", "city", "state", "postal_code", "country", "staff_notes",
    ];

    [Fact]
    public async Task Behavior_003_01_creates_the_patron_and_returns_its_number_card_number_and_names()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaMembers.Created(51, "123", "Mei Ling", "Tan")));

        var result = await AddAsync(host, KohaMembers.NewMember());

        Assert.True(result.IsAdded);
        Assert.Equal(51, result.Member.Id.Value);
        Assert.Equal("123", result.Member.CardNumber);
        Assert.Equal("Mei Ling", result.Member.FirstName);
        Assert.Equal("Tan", result.Member.LastName);
    }

    [Fact]
    public async Task Behavior_003_01_sends_each_field_as_the_mapping_of_part_3_says()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaMembers.Created()));

        await AddAsync(host, KohaMembers.NewMember());

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/patrons"), request.Uri);
        Assert.Equal("application/json", request.MediaType);
        var body = Body(request);
        Assert.Equal("Mei Ling", (string?)body["firstname"]);
        Assert.Equal("Tan", (string?)body["surname"]);
        Assert.Equal("陈美玲", (string?)body["other_name"]);
        Assert.Equal("2026-12-04", (string?)body["date_enrolled"]);
        Assert.Equal("2027-12-04", (string?)body["expiry_date"]);
        Assert.Equal("M3", (string?)body["category_id"]);
        Assert.Equal("FAMILY", (string?)body["statistics_1"]);
        Assert.Equal("F", (string?)body["gender"]);
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse("""[{"type":"IC","value":"900101011234"}]"""),
            body["extended_attributes"]));
        Assert.Equal("012-345 6789", (string?)body["phone"]);
        Assert.Equal("meiling@example.com", (string?)body["email"]);
        Assert.Equal("12 Jalan Example", (string?)body["address"]);
        Assert.Equal("Taman Example", (string?)body["address2"]);
        Assert.Equal("Kuala Lumpur", (string?)body["city"]);
        Assert.Equal("Wilayah Persekutuan", (string?)body["state"]);
        Assert.Equal("50000", (string?)body["postal_code"]);
        Assert.Equal("Malaysia", (string?)body["country"]);
        Assert.Equal("Prefers a phone call.", (string?)body["staff_notes"]);
        Assert.Equal(KohaTestHost.LibraryId, (string?)body["library_id"]);
    }

    [Fact]
    public async Task Behavior_003_02_sends_none_of_the_optional_fields_when_they_are_absent()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaMembers.Created()));

        var result = await AddAsync(host, KohaMembers.NewMember(KohaMembers.RequiredOnly()));

        Assert.True(result.IsAdded);
        var body = Body(Assert.Single(host.Api.Requests));
        Assert.All(OptionalFields, field => Assert.False(body.ContainsKey(field), $"{field} was sent."));
        Assert.Equal(MappedFields.Except(OptionalFields).Order(StringComparer.Ordinal), body.Select(pair => pair.Key).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Behavior_003_03_sends_only_the_fields_of_the_mapping_and_no_default_values()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaMembers.Created()));

        await AddAsync(host, KohaMembers.NewMember());

        var body = Body(Assert.Single(host.Api.Requests));
        Assert.Equal(MappedFields.Order(StringComparer.Ordinal), body.Select(pair => pair.Key).Order(StringComparer.Ordinal));
        Assert.False(body.ContainsKey("cardnumber"));
        Assert.False(body.ContainsKey("autorenew_checkouts"));
        Assert.False(body.ContainsKey("check_previous_checkout"));
        Assert.False(body.ContainsKey("patron_id"));
    }

    [Fact]
    public async Task Behavior_003_03_confirms_that_the_patron_is_not_a_duplicate_and_sends_no_override()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaMembers.Created()));

        await AddAsync(host, KohaMembers.NewMember());

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(["1"], request.Headers.GetValues("x-confirm-not-duplicate"));
        Assert.False(request.Headers.Contains("x-koha-override"));
        Assert.False(request.Headers.Contains("x-koha-embed"));
    }

    [Fact]
    public async Task Behavior_003_03_sends_a_userid_of_mo_and_32_hexadecimal_digits_that_differs_between_two_requests()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaMembers.Created()));

        await AddAsync(host, KohaMembers.NewMember());
        await AddAsync(host, KohaMembers.NewMember());

        var userids = host.Api.Requests.Select(request => (string?)Body(request)["userid"]).ToList();
        Assert.Equal(2, userids.Count);
        Assert.All(userids, userid => Assert.Matches(UseridPattern(), userid!));
        Assert.NotEqual(userids[0], userids[1]);
    }

    [Fact]
    public async Task Behavior_003_06_sends_the_trimmed_text_fields_and_the_normalized_ic()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaMembers.Created()));
        var request = KohaMembers.Valid() with
        {
            FirstName = SubmittedField.Of("  Mei Ling  "),
            Ic = SubmittedField.Of("s 1234567 a"),
            Gender = SubmittedField.Of("male"),
        };

        await AddAsync(host, KohaMembers.NewMember(request));

        var body = Body(Assert.Single(host.Api.Requests));
        Assert.Equal("Mei Ling", (string?)body["firstname"]);
        Assert.Equal("S1234567A", (string?)body["extended_attributes"]![0]!["value"]);
        Assert.Equal("M", (string?)body["gender"]);
    }

    [Fact]
    public async Task Behavior_003_08_reports_a_201_whose_self_renewal_available_is_the_number_0_as_added()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.Created,
            """{"patron_id":51,"cardnumber":"7","firstname":"Mei Ling","surname":"Tan","self_renewal_available":0,"check_previous_checkout":"inherit","autorenew_checkouts":1}""")));

        var result = await AddAsync(host, KohaMembers.NewMember());

        Assert.True(result.IsAdded);
        Assert.Equal("7", result.Member.CardNumber);
    }

    /// <summary>
    /// A 201 whose text cannot be read: a string or a property name with an unpaired surrogate escape, or a string
    /// with bytes that are not valid UTF-8. The escapes stand in the JSON text as written.
    /// </summary>
    public static TheoryData<string, Func<HttpResponseMessage>> UnreadableCreateAnswers => new()
    {
        { "surname escape", () => KohaResponses.Json(HttpStatusCode.Created, """{"patron_id":51,"cardnumber":"123","firstname":"Mei Ling","surname":"\ud800"}""") },
        { "cardnumber escape", () => KohaResponses.Json(HttpStatusCode.Created, """{"patron_id":51,"cardnumber":"12\udc003","firstname":"Mei Ling","surname":"Tan"}""") },
        { "property name escape", () => KohaResponses.Json(HttpStatusCode.Created, """{"patron_id":51,"cardnumber":"123","firstname":"Mei Ling","surname":"Tan","s\ud800urnamexx":"x"}""") },
        { "surname invalid UTF-8", () => KohaResponses.JsonWithInvalidUtf8(HttpStatusCode.Created, """{"patron_id":51,"cardnumber":"123","firstname":"Mei Ling","surname":"T#an"}""", "#") },
    };

    [Theory]
    [MemberData(nameof(UnreadableCreateAnswers))]
    public async Task Behavior_003_08_reports_a_201_that_cannot_be_read_as_an_invalid_response(
        string name,
        Func<HttpResponseMessage> answer)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var result = await AddAsync(host, KohaMembers.NewMember());

        Assert.True(AddMemberOutcome.InvalidResponse == result.Outcome, $"{name}: got {result.Outcome}.");
        var failure = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Equal("koha.invalid_response", failure.Values["ErrorCode"]);
        Assert.Equal(201, failure.Values["KohaStatus"]);
    }

    [Theory]
    [MemberData(nameof(UnreadableCreateAnswers))]
    public async Task Behavior_003_27_sends_no_payment_when_a_201_of_the_create_cannot_be_read(
        string name,
        Func<HttpResponseMessage> answer)
    {
        using var host = new KohaTestHost(api: (request, _) => Task.FromResult(request.RequestUri!.AbsolutePath switch
        {
            "/api/v1/patron_categories" => KohaResponses.Json(HttpStatusCode.OK, """[{"patron_category_id":"M3","category_type":"A","enrolment_fee":30}]"""),
            "/api/v1/authorised_value_categories/Bsort1/authorised_values" => KohaResponses.Json(HttpStatusCode.OK, """[{"value":"FAMILY","description":"Family"}]"""),
            "/api/v1/patrons" => answer(),
            _ => KohaMembers.PaymentRecorded(),
        }));

        var result = await host.Resolve<IAddMemberUseCase>()
            .ExecuteAsync(KohaMembers.Valid(), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

        Assert.True(result.Error?.Definition.Code == "koha.invalid_response", $"{name}: got {result.Error?.Definition.Code}.");
        Assert.DoesNotContain(host.Api.Requests, request => request.Uri.AbsolutePath.EndsWith("/account/credits", StringComparison.Ordinal));
        Assert.Single(host.Api.Requests, request => request.Method == HttpMethod.Post);
    }

    /// <summary>
    /// The payment is judged by its status alone, so a 201 whose text cannot be read is still recorded, and an
    /// unreadable failure answer is still "not confirmed" with no exception.
    /// </summary>
    [Theory]
    [InlineData(HttpStatusCode.Created, EnrolmentFeePayment.Recorded)]
    [InlineData(HttpStatusCode.BadRequest, EnrolmentFeePayment.NotConfirmed)]
    public async Task Behavior_003_25_reads_only_the_status_of_a_payment_answer_that_cannot_be_read(
        HttpStatusCode status,
        EnrolmentFeePayment expected)
    {
        foreach (var answer in new Func<HttpResponseMessage>[]
        {
            () => KohaResponses.Json(status, """{"account_line_id":91,"description":"\ud800","error":"\ud800","error_code":"x\udc00","n\ud800ame":1}"""),
            () => KohaResponses.JsonWithInvalidUtf8(status, """{"account_line_id":91,"description":"#","error":"#","error_code":"#"}""", "#"),
        })
        {
            using var host = new KohaTestHost(api: Answer(answer));

            var payment = await PayAsync(host, 51, 30m);

            Assert.Equal(expected, payment);
        }
    }

    [Fact]
    public async Task Behavior_003_08_returns_the_last_name_as_koha_stored_it()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaMembers.Created(51, "123", "Mei Ling", "TAN")));

        var result = await AddAsync(host, KohaMembers.NewMember());

        Assert.True(result.IsAdded);
        Assert.Equal("TAN", result.Member.LastName);
    }

    [Fact]
    public async Task Behavior_003_09_reports_a_400_with_attribute_not_unique_as_ic_already_registered()
    {
        using var host = new KohaTestHost(api: Answer(KohaMembers.IcNotUnique));

        var result = await AddAsync(host, KohaMembers.NewMember());

        Assert.Equal(AddMemberOutcome.IcAlreadyRegistered, result.Outcome);
        Assert.Single(host.Api.Requests);
    }

    public static TheoryData<string, Func<HttpResponseMessage>, AddMemberOutcome> KohaAnswers => new()
    {
        { "401", () => KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Invalid token"}""", KohaResponses.Utf8WithoutHyphen), AddMemberOutcome.AuthenticationFailed },
        { "403", () => KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"Forbidden","required_permissions":{"borrowers":"edit_borrowers"}}""", KohaResponses.Utf8WithoutHyphen), AddMemberOutcome.AuthenticationFailed },
        { "429", () => KohaResponses.Status(HttpStatusCode.TooManyRequests), AddMemberOutcome.Unavailable },
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"Something went wrong","error_code":"internal_server_error"}"""), AddMemberOutcome.Unavailable },
        { "502", () => KohaResponses.Json(HttpStatusCode.BadGateway, "<html>Bad gateway</html>", "text/html"), AddMemberOutcome.Unavailable },
        { "503", () => KohaResponses.Json(HttpStatusCode.ServiceUnavailable, """{"error":"Under maintenance"}"""), AddMemberOutcome.Unavailable },
        { "504", () => KohaResponses.Status(HttpStatusCode.GatewayTimeout), AddMemberOutcome.Unavailable },
        { "301", () => KohaResponses.Redirect(), AddMemberOutcome.InvalidResponse },
        { "307", () => KohaResponses.Redirect(HttpStatusCode.TemporaryRedirect), AddMemberOutcome.InvalidResponse },
        { "200", () => KohaResponses.Json(HttpStatusCode.OK, KohaMembers.CreatedJson(51, "123", "Mei Ling", "Tan")), AddMemberOutcome.InvalidResponse },
        { "400 without error_code", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"Given category_id does not exist"}"""), AddMemberOutcome.InvalidResponse },
        { "400 invalid_attribute_type", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"Tried to use an invalid attribute type. type=IC","error_code":"invalid_attribute_type"}"""), AddMemberOutcome.InvalidResponse },
        { "400 errors list", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"errors":[{"message":"Expected string - got null.","path":"/body/surname"}],"status":400}"""), AddMemberOutcome.InvalidResponse },
        { "400 HTML", () => KohaResponses.Json(HttpStatusCode.BadRequest, "<html></html>", "text/html"), AddMemberOutcome.InvalidResponse },
        { "404", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Not found"}"""), AddMemberOutcome.InvalidResponse },
        { "400 that cannot be read", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"\ud800","e\ud800rror_code":"x"}"""), AddMemberOutcome.InvalidResponse },
        { "500 that cannot be read", () => KohaResponses.JsonWithInvalidUtf8(HttpStatusCode.InternalServerError, """{"error":"#","error_code":"#"}""", "#"), AddMemberOutcome.Unavailable },
        { "409", () => KohaResponses.Json(HttpStatusCode.Conflict, """{"error":"A patron with that userid already exists","conflict":"userid"}"""), AddMemberOutcome.InvalidResponse },
        { "201 cardnumber null", () => KohaMembers.Created(51, null, "Mei Ling", "Tan"), AddMemberOutcome.InvalidResponse },
        { "201 cardnumber empty", () => KohaMembers.Created(51, "", "Mei Ling", "Tan"), AddMemberOutcome.InvalidResponse },
        { "201 cardnumber missing", () => KohaResponses.Json(HttpStatusCode.Created, """{"patron_id":51,"firstname":"Mei Ling","surname":"Tan"}"""), AddMemberOutcome.InvalidResponse },
        { "201 cardnumber number", () => KohaResponses.Json(HttpStatusCode.Created, """{"patron_id":51,"cardnumber":123,"firstname":"Mei Ling","surname":"Tan"}"""), AddMemberOutcome.InvalidResponse },
        { "201 patron_id missing", () => KohaResponses.Json(HttpStatusCode.Created, """{"cardnumber":"123","firstname":"Mei Ling","surname":"Tan"}"""), AddMemberOutcome.InvalidResponse },
        { "201 patron_id 0", () => KohaMembers.Created(0, "123", "Mei Ling", "Tan"), AddMemberOutcome.InvalidResponse },
        { "201 patron_id negative", () => KohaMembers.Created(-1, "123", "Mei Ling", "Tan"), AddMemberOutcome.InvalidResponse },
        { "201 patron_id string", () => KohaResponses.Json(HttpStatusCode.Created, """{"patron_id":"51","cardnumber":"123","firstname":"Mei Ling","surname":"Tan"}"""), AddMemberOutcome.InvalidResponse },
        { "201 patron_id beyond int", () => KohaResponses.Json(HttpStatusCode.Created, """{"patron_id":2147483648,"cardnumber":"123","firstname":"Mei Ling","surname":"Tan"}"""), AddMemberOutcome.InvalidResponse },
        { "201 surname missing", () => KohaResponses.Json(HttpStatusCode.Created, """{"patron_id":51,"cardnumber":"123","firstname":"Mei Ling"}"""), AddMemberOutcome.InvalidResponse },
        { "201 surname null", () => KohaMembers.Created(51, "123", "Mei Ling", null), AddMemberOutcome.InvalidResponse },
        { "201 firstname missing", () => KohaResponses.Json(HttpStatusCode.Created, """{"patron_id":51,"cardnumber":"123","surname":"Tan"}"""), AddMemberOutcome.InvalidResponse },
        { "201 firstname number", () => KohaResponses.Json(HttpStatusCode.Created, """{"patron_id":51,"cardnumber":"123","firstname":5,"surname":"Tan"}"""), AddMemberOutcome.InvalidResponse },
        { "201 unreadable", () => KohaResponses.Json(HttpStatusCode.Created, "<html>created</html>", "text/html"), AddMemberOutcome.InvalidResponse },
        { "201 truncated JSON", () => KohaResponses.Json(HttpStatusCode.Created, """{"patron_id":51,"card"""), AddMemberOutcome.InvalidResponse },
        { "201 null", () => KohaResponses.Json(HttpStatusCode.Created, "null"), AddMemberOutcome.InvalidResponse },
        { "201 array", () => KohaResponses.Json(HttpStatusCode.Created, "[]"), AddMemberOutcome.InvalidResponse },
        { "201 empty", () => KohaResponses.Status(HttpStatusCode.Created), AddMemberOutcome.InvalidResponse },
    };

    [Theory]
    [MemberData(nameof(KohaAnswers))]
    public async Task Behavior_003_08_translates_each_answer_of_koha_and_sends_the_create_one_time(
        string name,
        Func<HttpResponseMessage> answer,
        AddMemberOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var result = await AddAsync(host, KohaMembers.NewMember());

        Assert.True(expected == result.Outcome, $"{name}: expected {expected}, got {result.Outcome}.");
        Assert.Single(host.Api.Requests);
        var failure = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains("members.add", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Logs_koha_status_400_without_an_error_code_so_that_a_wrong_library_id_can_be_recognized()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.BadRequest,
            """{"error":"Given library_id does not exist"}""")));

        await AddAsync(host, KohaMembers.NewMember());

        var failure = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains("members.add", failure.Message, StringComparison.Ordinal);
        Assert.Equal(400, failure.Values["KohaStatus"]);
        Assert.Null(failure.Values["KohaErrorCode"]);
        Assert.DoesNotContain("library_id does not exist", failure.AllText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Behavior_003_11_sends_the_create_one_time_after_a_401_and_the_next_request_gets_a_new_token()
    {
        var issued = 0;
        var answers = new Queue<HttpResponseMessage>(
        [
            KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Invalid token"}""", KohaResponses.Utf8WithoutHyphen),
            KohaResponses.Json(HttpStatusCode.OK, "[]"),
        ]);
        using var host = new KohaTestHost(
            oauth: (_, _) => Task.FromResult(KohaResponses.Token(token: $"token-{Interlocked.Increment(ref issued)}")),
            api: Answer(answers.Dequeue));

        var result = await AddAsync(host, KohaMembers.NewMember());
        await host.Resolve<IListMemberGroupsGateway>().ListMemberGroupsAsync(TestContext.Current.CancellationToken);

        Assert.Equal(AddMemberOutcome.AuthenticationFailed, result.Outcome);
        Assert.Equal(2, host.Api.Requests.Count);
        Assert.Equal(HttpMethod.Post, host.Api.Requests[0].Method);
        Assert.Equal("token-1", host.Api.Requests[0].Authorization?.Parameter);
        Assert.Equal(HttpMethod.Get, host.Api.Requests[1].Method);
        Assert.Equal("token-2", host.Api.Requests[1].Authorization?.Parameter);
        Assert.Equal(2, host.OAuth.Requests.Count);
    }

    [Fact]
    public async Task Behavior_003_11_sends_the_create_one_time_after_a_connection_failure()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        var result = await AddAsync(host, KohaMembers.NewMember());

        Assert.Equal(AddMemberOutcome.Unavailable, result.Outcome);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Behavior_003_08_reports_a_response_that_is_cut_off_as_unavailable()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.CutOff(HttpStatusCode.Created, """{"patron_id":51,"card""")));

        var result = await AddAsync(host, KohaMembers.NewMember());

        Assert.Equal(AddMemberOutcome.Unavailable, result.Outcome);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Behavior_003_11_sends_the_create_one_time_when_the_deadline_expires()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaMembers.Created();
        });

        var pending = host.Resolve<IAddMemberGateway>().AddMemberAsync(KohaMembers.NewMember(), CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var result = await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
        Assert.Equal(AddMemberOutcome.Unavailable, result.Outcome);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Reports_a_failure_to_get_a_token_as_authentication_failure_without_sending_the_create()
    {
        using var host = new KohaTestHost(oauth: (_, _) => Task.FromResult(
            KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"access_denied"}""", KohaResponses.Utf8WithoutHyphen)));

        var result = await AddAsync(host, KohaMembers.NewMember());

        Assert.Equal(AddMemberOutcome.AuthenticationFailed, result.Outcome);
        Assert.Empty(host.Api.Requests);
    }

    [Fact]
    public async Task Lets_the_callers_cancellation_during_the_create_travel_up_and_logs_no_failure()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaMembers.Created();
        });
        using var caller = new CancellationTokenSource();

        var pending = host.Resolve<IAddMemberGateway>().AddMemberAsync(KohaMembers.NewMember(), caller.Token);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        await caller.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Fact]
    public async Task Behavior_003_25_records_the_payment_with_exactly_amount_credit_type_and_library_id()
    {
        using var host = new KohaTestHost(api: Answer(KohaMembers.PaymentRecorded));

        var payment = await PayAsync(host, 51, 30m);

        Assert.Equal(EnrolmentFeePayment.Recorded, payment);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/patrons/51/account/credits"), request.Uri);
        Assert.Equal("application/json", request.MediaType);
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""{"amount":30,"credit_type":"PAYMENT","library_id":"MAIN"}"""),
                JsonNode.Parse(request.Body!)),
            request.Body);
    }

    [Fact]
    public async Task Behavior_003_25_sends_a_fee_with_a_fraction_as_it_is()
    {
        using var host = new KohaTestHost(api: Answer(KohaMembers.PaymentRecorded));

        await PayAsync(host, 51, 12.5m);

        Assert.Equal(12.5m, (decimal)Body(Assert.Single(host.Api.Requests))["amount"]!);
    }

    [Theory]
    [InlineData("""{"account_line_id":"x","amount":"-30"}""")]
    [InlineData("null")]
    [InlineData("<html>created</html>")]
    [InlineData("")]
    public async Task Behavior_003_25_reads_only_the_status_of_the_payment_answer(string body)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.Created, body)));

        var payment = await PayAsync(host, 51, 30m);

        Assert.Equal(EnrolmentFeePayment.Recorded, payment);
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    public static TheoryData<string, Func<HttpResponseMessage>, string, int?, string?> PaymentFailures => new()
    {
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"Invalid credit","error_code":"invalid_credit"}"""), "koha.invalid_response", 400, "invalid_credit" },
        { "401", () => KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Invalid token"}""", KohaResponses.Utf8WithoutHyphen), "koha.authentication_failed", 401, null },
        { "403", () => KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"Forbidden"}""", KohaResponses.Utf8WithoutHyphen), "koha.authentication_failed", 403, null },
        { "404", () => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Patron not found","error_code":"not_found"}"""), "koha.invalid_response", 404, "not_found" },
        { "429", () => KohaResponses.Status(HttpStatusCode.TooManyRequests), "koha.unavailable", 429, null },
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"Something went wrong","error_code":"internal_server_error"}"""), "koha.unavailable", 500, "internal_server_error" },
        { "503", () => KohaResponses.Json(HttpStatusCode.ServiceUnavailable, """{"error":"Under maintenance"}"""), "koha.unavailable", 503, null },
        { "301", () => KohaResponses.Redirect(), "koha.invalid_response", 301, null },
        { "200", () => KohaResponses.Json(HttpStatusCode.OK, "{}"), "koha.invalid_response", 200, null },
        { "400 error_code with odd characters", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error_code":"bad\ncode S1234567A"}"""), "koha.invalid_response", 400, null },
    };

    [Theory]
    [MemberData(nameof(PaymentFailures))]
    public async Task Behavior_003_27_reports_each_failure_of_the_payment_as_not_confirmed_and_sends_it_one_time(
        string name,
        Func<HttpResponseMessage> answer,
        string internalCode,
        int? status,
        string? errorCode)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var payment = await PayAsync(host, 51, 30m);

        Assert.True(EnrolmentFeePayment.NotConfirmed == payment, $"{name}: got {payment}.");
        Assert.Single(host.Api.Requests);
        AssertPaymentFailureLogged(host, internalCode, status, errorCode);
    }

    [Fact]
    public async Task Behavior_003_27_discards_the_token_after_a_401_on_the_payment()
    {
        var issued = 0;
        var answers = new Queue<HttpResponseMessage>(
        [
            KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Invalid token"}""", KohaResponses.Utf8WithoutHyphen),
            KohaResponses.Json(HttpStatusCode.OK, "[]"),
        ]);
        using var host = new KohaTestHost(
            oauth: (_, _) => Task.FromResult(KohaResponses.Token(token: $"token-{Interlocked.Increment(ref issued)}")),
            api: Answer(answers.Dequeue));

        var payment = await PayAsync(host, 51, 30m);
        await host.Resolve<IListMemberGroupsGateway>().ListMemberGroupsAsync(TestContext.Current.CancellationToken);

        Assert.Equal(EnrolmentFeePayment.NotConfirmed, payment);
        Assert.Equal("token-1", host.Api.Requests[0].Authorization?.Parameter);
        Assert.Equal("token-2", host.Api.Requests[1].Authorization?.Parameter);
    }

    [Fact]
    public async Task Behavior_003_27_reports_a_token_that_cannot_be_obtained_as_not_confirmed()
    {
        using var host = new KohaTestHost(oauth: (_, _) => Task.FromResult(
            KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"access_denied"}""", KohaResponses.Utf8WithoutHyphen)));

        var payment = await PayAsync(host, 51, 30m);

        Assert.Equal(EnrolmentFeePayment.NotConfirmed, payment);
        Assert.Empty(host.Api.Requests);
        AssertPaymentFailureLogged(host, "koha.authentication_failed", null, null);
    }

    [Fact]
    public async Task Behavior_003_27_reports_a_connection_failure_as_not_confirmed()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        var payment = await PayAsync(host, 51, 30m);

        Assert.Equal(EnrolmentFeePayment.NotConfirmed, payment);
        Assert.Single(host.Api.Requests);
        AssertPaymentFailureLogged(host, "koha.unavailable", null, null);
    }

    [Fact]
    public async Task Behavior_003_27_reports_a_response_that_is_cut_off_as_not_confirmed()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.CutOff(HttpStatusCode.Created, """{"account_line_id":91,""")));

        var payment = await PayAsync(host, 51, 30m);

        Assert.Equal(EnrolmentFeePayment.NotConfirmed, payment);
        Assert.Single(host.Api.Requests);
        AssertPaymentFailureLogged(host, "koha.unavailable", null, null);
    }

    [Fact]
    public async Task Behavior_003_27_reports_the_deadline_expiring_as_not_confirmed()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaMembers.PaymentRecorded();
        });

        var pending = host.Resolve<IAddMemberGateway>().RecordEnrolmentFeePaymentAsync(KohaMembers.Id(51), 30m, CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var payment = await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
        Assert.Equal(EnrolmentFeePayment.NotConfirmed, payment);
        Assert.Single(host.Api.Requests);
        AssertPaymentFailureLogged(host, "koha.unavailable", null, null);
    }

    [Fact]
    public async Task Lets_the_callers_cancellation_during_the_payment_travel_up_and_logs_the_patron_number_as_information()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaMembers.PaymentRecorded();
        });
        using var caller = new CancellationTokenSource();

        var pending = host.Resolve<IAddMemberGateway>().RecordEnrolmentFeePaymentAsync(KohaMembers.Id(51), 30m, caller.Token);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        await caller.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
        var stopped = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Information && entry.Category.Contains("Member", StringComparison.Ordinal));
        Assert.Contains("members.add", stopped.Message, StringComparison.Ordinal);
        Assert.Equal(51, stopped.Values["PatronId"]);
    }

    [Fact]
    public async Task Sends_no_payment_when_the_caller_has_already_left_and_logs_the_patron_number_as_information()
    {
        using var host = new KohaTestHost(api: Answer(KohaMembers.PaymentRecorded));
        using var caller = new CancellationTokenSource();
        await caller.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => host.Resolve<IAddMemberGateway>().RecordEnrolmentFeePaymentAsync(KohaMembers.Id(51), 30m, caller.Token));

        Assert.Empty(host.Api.Requests);
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
        var stopped = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Information && entry.Category.Contains("Member", StringComparison.Ordinal));
        Assert.Contains("members.add", stopped.Message, StringComparison.Ordinal);
        Assert.Equal(51, stopped.Values["PatronId"]);
    }

    public static TheoryData<string> PrivacyScenarios => [.. PrivacyHosts.Keys];

    /// <summary>
    /// Koha's answers for the tests of behavior 18. Every member value and every error text of Koha in them is one that
    /// a log line cannot hold by chance: each holds the marker <c>Zqx18</c>, or is a value of
    /// <see cref="KohaMembers.Distinctive"/>.
    /// </summary>
    private static readonly Dictionary<string, Func<KohaTestHost>> PrivacyHosts = new()
    {
        ["added"] = () => new KohaTestHost(api: Answer(() => KohaMembers.Created(51, KohaMembers.DistinctiveCardNumber, "Zqx18FirstName", "Zqx18LastName"))),
        ["ic not unique"] = () => new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"Zqx18KohaText unique constraint. type=IC value=ZQX18IC907315","error_code":"attribute_not_unique"}"""))),
        ["400 invalid_attribute_type"] = () => new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"Zqx18KohaText invalid attribute type. type=IC value=ZQX18IC907315","error_code":"invalid_attribute_type"}"""))),
        ["409 userid"] = () => new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.Conflict, """{"error":"Zqx18KohaText userid Zqx18FirstName Zqx18LastName","conflict":"userid"}"""))),
        ["500 with text"] = () => new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"Zqx18KohaText DBI error near 'zqx18.email@zqx18.example'","error_code":"internal_server_error"}"""))),
        ["201 cardnumber null"] = () => new KohaTestHost(api: Answer(() => KohaMembers.Created(51, null, "Zqx18FirstName", "Zqx18LastName"))),
        ["201 unreadable"] = () => new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.Created, "<html>Zqx18KohaText ZQX18IC907315 80417263950318</html>", "text/html"))),
        ["connection failure"] = () => new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure()),
    };

    [Theory]
    [MemberData(nameof(PrivacyScenarios))]
    public async Task Behavior_003_18_logs_no_field_value_and_no_error_text_of_koha_for_the_create(string scenario)
    {
        using var host = PrivacyHosts[scenario]();

        await AddAsync(host, KohaMembers.NewMember(KohaMembers.Distinctive()));

        Assert.Contains(host.Api.Requests, request => request.Body?.Contains("\"userid\":\"mo-", StringComparison.Ordinal) == true);
        AssertNoMemberValueLogged(host);
    }

    [Theory]
    [InlineData(HttpStatusCode.Created, """{"account_line_id":91,"description":"Zqx18FirstName Zqx18LastName"}""")]
    [InlineData(HttpStatusCode.BadRequest, """{"error":"Zqx18KohaText Zqx18FirstName Zqx18LastName ZQX18IC907315 owes nothing","error_code":"no_debt"}""")]
    [InlineData(HttpStatusCode.NotFound, """{"error":"Zqx18KohaText ZQX18IC907315 not found","error_code":"not_found"}""")]
    public async Task Behavior_003_18_logs_no_field_value_and_no_error_text_of_koha_for_the_payment(HttpStatusCode status, string body)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, body)));

        await PayAsync(host, 51, 30m);

        AssertNoMemberValueLogged(host);
    }

    /// <summary>
    /// Searches the log for every value of <see cref="KohaMembers.Distinctive"/>, for the marker that every error text
    /// of Koha in these tests holds, and for each user ID that the adapter generated and sent. Each is a string that a
    /// log line cannot hold by chance.
    /// </summary>
    private static void AssertNoMemberValueLogged(KohaTestHost host)
    {
        var text = string.Join('\n', host.Logs.Entries.Select(entry => entry.AllText));
        var userIds = host.Api.Requests
            .Select(request => request.Body is { } body ? JsonNode.Parse(body)?["userid"]?.GetValue<string>() : null)
            .OfType<string>();
        string[] fields =
        [
            "Zqx18FirstName", "Zqx18LastName", "Zqx18陈美玲", "Zqx18Group", "Zqx18 Mobile 6127", "Zqx18 Address One",
            "Zqx18 Address Two", "Zqx18City", "Zqx18State", "Zqx18Postcode", "Zqx18Country", "Zqx18 Note",
            "Zqx18KohaText",
        ];
        Assert.All(
            [.. fields, .. KohaMembers.DistinctiveValues, .. userIds],
            value => Assert.DoesNotContain(value, text, StringComparison.Ordinal));
    }

    private static void AssertPaymentFailureLogged(KohaTestHost host, string internalCode, int? status, string? errorCode)
    {
        var failure = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains("members.add", failure.Message, StringComparison.Ordinal);
        Assert.Equal(51, failure.Values["PatronId"]);
        Assert.Equal(internalCode, failure.Values["ErrorCode"]);
        Assert.Equal(status, failure.Values["KohaStatus"]);
        Assert.Equal(errorCode, failure.Values["KohaErrorCode"]);
    }

    private static JsonObject Body(RecordedRequest request) =>
        Assert.IsType<JsonObject>(JsonNode.Parse(request.Body ?? "null"));

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(
        Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<AddMemberGatewayResult> AddAsync(KohaTestHost host, NewMember member) =>
        host.Resolve<IAddMemberGateway>()
            .AddMemberAsync(member, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static Task<EnrolmentFeePayment> PayAsync(KohaTestHost host, int patronId, decimal amount) =>
        host.Resolve<IAddMemberGateway>()
            .RecordEnrolmentFeePaymentAsync(KohaMembers.Id(patronId), amount, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    [GeneratedRegex("^mo-[0-9a-f]{32}$")]
    private static partial Regex UseridPattern();
}
