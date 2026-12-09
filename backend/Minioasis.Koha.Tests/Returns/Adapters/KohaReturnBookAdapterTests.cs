using Microsoft.Extensions.Logging;
using Minioasis.Application.Returns.Abstractions;
using Minioasis.Application.Returns.Outcomes;
using Minioasis.Application.Returns.Results;
using Minioasis.Koha.Tests.Returns.TestDoubles;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Koha.Tests.Returns.Adapters;

public sealed class KohaReturnBookAdapterTests
{
    [Fact]
    public async Task Rule_008_2_sends_one_checkin_with_only_the_barcode_and_the_embeds()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaReturns.Ok(KohaReturns.Checkin())));

        await ReturnAsync(host, "MO-0001");

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/checkins"), request.Uri);
        Assert.Equal(["checkout.patron,item.biblio,hold.patron"], request.Headers.GetValues("x-koha-embed"));
        Assert.False(request.Headers.Contains("x-koha-override"));
        Assert.Equal("application/json", request.MediaType);
        var body = JsonNode.Parse(request.Body!)!.AsObject();
        Assert.Equal(["external_id"], body.Select(property => property.Key));
        Assert.Equal("MO-0001", body["external_id"]!.GetValue<string>());
    }

    [Fact]
    public async Task Rule_008_3_a_200_is_the_return_with_the_book_the_member_and_kohas_date_times()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaReturns.Ok(KohaReturns.Checkin())));

        var result = await ReturnAsync(host, "mo-0001");

        Assert.True(result.IsReturned);
        var book = result.Book;
        Assert.Equal((233, "MO-0001", "The Little Prince"), (book.BibliographicRecordId, book.Barcode, book.Title));
        Assert.Equal(DateTimeOffset.Parse("2026-12-09T16:52:11+08:00", CultureInfo.InvariantCulture), book.ReturnedAt);
        Assert.Equal(TimeSpan.FromHours(8), book.ReturnedAt.Offset);
        Assert.Equal(DateTimeOffset.Parse("2026-12-23T23:59:00+08:00", CultureInfo.InvariantCulture), book.DueAt);
        Assert.Equal(TimeSpan.FromHours(8), book.DueAt.Offset);
        var member = book.Member!;
        Assert.Equal((42, KohaReturns.MemberCardNumber, KohaReturns.MemberFirstName, "Tan"), (member.Id.Value, member.CardNumber, member.FirstName, member.LastName));
        Assert.Null(book.Reservation);
    }

    [Fact]
    public async Task Rule_008_5_a_return_without_a_patron_has_no_member()
    {
        var checkin = KohaReturns.Checkin();
        checkin["checkout"] = KohaReturns.Checkout(patron: null);
        using var host = new KohaTestHost(api: Answer(() => KohaReturns.Ok(checkin.DeepClone())));

        var result = await ReturnAsync(host, "MO-0001");

        Assert.True(result.IsReturned);
        Assert.Null(result.Book.Member);
    }

    public static TheoryData<string, string> SetAsideMessages => new()
    {
        { "hold_auto_filled after hold_found reserved, as Koha sends them with HoldsAutoFill on", """[{"message":"hold_found","payload":{"status":"reserved","patron_id":57}},{"message":"hold_auto_filled","payload":{"reserve_id":3}}]""" },
        { "hold_found waiting", """[{"message":"hold_found","payload":{"status":"waiting","patron_id":57}}]""" },
    };

    [Theory]
    [MemberData(nameof(SetAsideMessages))]
    public async Task Rule_008_4_a_reservation_that_koha_set_aside_names_the_reader(string name, string messages)
    {
        var checkin = KohaReturns.Checkin(KohaReturns.Hold(KohaReturns.Patron(57, "219", "Zhi Hao", "Wang")));
        checkin["messages"] = JsonNode.Parse(messages);
        using var host = new KohaTestHost(api: Answer(() => KohaReturns.Ok(checkin.DeepClone())));

        var result = await ReturnAsync(host, "MO-0001");

        var reservation = result.Book!.Reservation;
        Assert.True(reservation is { SetAside: true }, name);
        Assert.Equal((57, "219", "Zhi Hao", "Wang"), (reservation.Reader!.Id.Value, reservation.Reader.CardNumber, reservation.Reader.FirstName, reservation.Reader.LastName));
        Assert.Null(reservation.Cause);
    }

    [Fact]
    public async Task Rule_008_4_a_reservation_set_aside_without_a_reader_in_the_answer_has_no_reader()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaReturns.Ok(
            KohaReturns.Checkin(hold: null, KohaReturns.Message("hold_auto_filled", new JsonObject { ["reserve_id"] = 3 })))));

        var result = await ReturnAsync(host, "MO-0001");

        Assert.True(result.Book!.Reservation is { SetAside: true, Reader: null });
    }

    public static TheoryData<string, string> NotSetAsideMessages => new()
    {
        { """[{"message":"hold_found","payload":{"status":"reserved","patron_id":57}}]""", "hold_found status reserved" },
        { """[{"message":"hold_found","payload":{"status":"reserved"}},{"message":"hold_auto_fill_failed","payload":{"error_code":"hold_not_found"}}]""", "hold_found status reserved; hold_auto_fill_failed error_code hold_not_found" },
        { """[{"message":"hold_auto_fill_failed","payload":{"error_code":"item_checked_out"}}]""", "hold_auto_fill_failed error_code item_checked_out" },
    };

    [Theory]
    [MemberData(nameof(NotSetAsideMessages))]
    public async Task Rule_008_4_a_reservation_that_koha_did_not_set_aside_has_no_reader_and_keeps_kohas_cause(string messages, string cause)
    {
        var checkin = KohaReturns.Checkin(KohaReturns.Hold(KohaReturns.Patron(57, "219", "Zhi Hao", "Wang")));
        checkin["messages"] = JsonNode.Parse(messages);
        using var host = new KohaTestHost(api: Answer(() => KohaReturns.Ok(checkin.DeepClone())));

        var result = await ReturnAsync(host, "MO-0001");

        Assert.True(result.IsReturned);
        var reservation = result.Book.Reservation!;
        Assert.False(reservation.SetAside);
        Assert.Null(reservation.Reader);
        Assert.Equal(cause, reservation.Cause);
    }

    [Fact]
    public async Task Rule_008_4_other_messages_mean_no_reservation()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaReturns.Ok(KohaReturns.Checkin(
            hold: null,
            KohaReturns.Message("debarred", new JsonObject { ["until"] = "2026-12-31" }),
            KohaReturns.Message("transferred", new JsonObject { ["to_library"] = "CPL" })))));

        var result = await ReturnAsync(host, "MO-0001");

        Assert.True(result.IsReturned);
        Assert.Null(result.Book.Reservation);
    }

    [Fact]
    public async Task Rule_008_3_a_412_that_confirms_only_not_issued_is_not_on_loan()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaReturns.ConfirmationRequired("not_issued")));

        var result = await ReturnAsync(host, "MO-0001");

        Assert.Equal(ReturnBookOutcome.NotOnLoan, result.Outcome);
        Assert.Single(host.Api.Requests);
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Theory]
    [InlineData("item_parts")]
    [InlineData("not_issued", "items_bundle")]
    public async Task Rule_008_3_a_412_that_confirms_anything_else_is_refused_and_not_confirmed(params string[] confirms)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaReturns.ConfirmationRequired(confirms)));

        var result = await ReturnAsync(host, "MO-0001");

        Assert.Equal(ReturnBookOutcome.Refused, result.Outcome);
        Assert.Single(host.Api.Requests);
        var logged = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Equal("confirmation_required", logged.Values["KohaErrorCode"]);
        Assert.Equal(string.Join(", ", confirms.Order(StringComparer.Ordinal)), logged.Values["KohaReasons"]);
    }

    [Fact]
    public async Task Rule_008_3_a_403_checkin_blocked_is_refused_and_logs_kohas_code()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.Forbidden,
            """{"error":"Checkin blocked","error_code":"checkin_blocked","blockers":{"blocked_withdrawn":1},"checkin_id":49}""")));

        var result = await ReturnAsync(host, "MO-0001");

        Assert.Equal(ReturnBookOutcome.Refused, result.Outcome);
        var logged = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Equal("checkin_blocked", logged.Values["KohaErrorCode"]);
        Assert.Equal("blocked_withdrawn", logged.Values["KohaReasons"]);
        Assert.Equal("MO-0001", logged.Values["Barcode"]);
    }

    [Fact]
    public async Task Rule_008_3_a_404_not_found_is_a_book_that_koha_does_not_have()
    {
        using var host = new KohaTestHost(api: Answer(KohaResponses.ItemNotFound));

        var result = await ReturnAsync(host, "MO-0001");

        Assert.Equal(ReturnBookOutcome.BookNotFound, result.Outcome);
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, """{"error":"Authentication failure."}""", ReturnBookOutcome.AuthenticationFailed)]
    [InlineData(HttpStatusCode.Forbidden, """{"error":"Authorization failure. Missing required permission(s).","required_permissions":{"circulate":"circulate_remaining_permissions"}}""", ReturnBookOutcome.AuthenticationFailed)]
    [InlineData(HttpStatusCode.TooManyRequests, "{}", ReturnBookOutcome.Unavailable)]
    [InlineData(HttpStatusCode.InternalServerError, """{"error":"Something went wrong","error_code":"checkin_failed"}""", ReturnBookOutcome.Unavailable)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "{}", ReturnBookOutcome.Unavailable)]
    [InlineData(HttpStatusCode.NotFound, """{"error":"Not found"}""", ReturnBookOutcome.InvalidResponse)]
    [InlineData(HttpStatusCode.PreconditionFailed, """{"error_code":"confirmation_required","confirms":{}}""", ReturnBookOutcome.InvalidResponse)]
    [InlineData(HttpStatusCode.Conflict, """{"error_code":"item_without_barcode"}""", ReturnBookOutcome.InvalidResponse)]
    [InlineData(HttpStatusCode.BadRequest, """{"error_code":"missing_item_identifier"}""", ReturnBookOutcome.InvalidResponse)]
    public async Task Rule_008_3_every_other_answer_is_translated_as_in_brief_001_and_not_sent_again(
        HttpStatusCode status,
        string json,
        ReturnBookOutcome outcome)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, json)));

        var result = await ReturnAsync(host, "MO-0001");

        Assert.Equal(outcome, result.Outcome);
        Assert.Single(host.Api.Requests);
        var logged = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Equal((int)status, logged.Values["KohaStatus"]);
    }

    public static TheoryData<string, string> UnusableReturns => new()
    {
        { "not JSON", "<html>" },
        { "no checkout_id", RemovedFromCheckin("checkout_id") },
        { "a null checkout_id", """{"checkout_id":null,"messages":[{"message":"not_issued"}]}""" },
        { "no checkout", RemovedFromCheckin("checkout") },
        { "no item", RemovedFromCheckin("item") },
        { "an item without its title record", WithItem(new JsonObject { ["item_id"] = 232, ["external_id"] = "MO-0001", ["biblio"] = null }) },
        { "a checkout without a return date-time", WithCheckout("checkin_date", null) },
        { "a due date-time without an offset", WithCheckout("due_date", "2026-12-23 23:59:00") },
    };

    [Theory]
    [MemberData(nameof(UnusableReturns))]
    public async Task Rule_008_3_a_200_without_a_usable_return_is_an_invalid_response(string name, string json)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, json)));

        var result = await ReturnAsync(host, "MO-0001");

        Assert.True(result.Outcome == ReturnBookOutcome.InvalidResponse, $"{name}: {result.Outcome}");
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Part_008_5_a_connection_failure_is_unavailable_and_not_sent_again()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        var result = await ReturnAsync(host, "MO-0001");

        Assert.Equal(ReturnBookOutcome.Unavailable, result.Outcome);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Part_008_5_a_checkin_that_passes_the_deadline_is_unavailable_and_not_sent_again()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaReturns.Ok(KohaReturns.Checkin());
        });

        var pending = host.Resolve<IReturnBookGateway>().ReturnBookAsync(KohaReturns.Barcode("MO-0001"), CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var result = await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
        Assert.Equal(ReturnBookOutcome.Unavailable, result.Outcome);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Lets_the_callers_cancellation_travel_up_and_logs_no_failure()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaReturns.Ok(KohaReturns.Checkin());
        });
        using var caller = new CancellationTokenSource();

        var pending = host.Resolve<IReturnBookGateway>().ReturnBookAsync(KohaReturns.Barcode("MO-0001"), caller.Token);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        await caller.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Fact]
    public async Task Part_008_3_logs_no_name_and_no_card_number()
    {
        var unusable = KohaReturns.Checkin(KohaReturns.Hold(KohaReturns.Patron()), KohaReturns.Message("hold_found", new JsonObject { ["status"] = "reserved", ["patron_id"] = 42 }));
        unusable.Remove("checkout_id");
        var answers = new Queue<HttpResponseMessage>(
        [
            KohaReturns.Ok(unusable),
            KohaResponses.Json(
                HttpStatusCode.Forbidden,
                new JsonObject
                {
                    ["error_code"] = "checkin_blocked",
                    ["blockers"] = new JsonObject { ["wrong_branch"] = new JsonObject { ["wrong_branch"] = KohaReturns.MemberFirstName } },
                }.ToJsonString()),
            KohaResponses.Json(HttpStatusCode.InternalServerError, $$"""{"error":"{{KohaReturns.MemberCardNumber}}"}"""),
        ]);
        using var host = new KohaTestHost(api: Answer(answers.Dequeue));

        await ReturnAsync(host, "MO-0001");
        await ReturnAsync(host, "MO-0001");
        await ReturnAsync(host, "MO-0001");

        Assert.NotEmpty(host.Logs.Entries);
        Assert.All(host.Logs.Entries, entry =>
        {
            Assert.DoesNotContain(KohaReturns.MemberFirstName, entry.AllText, StringComparison.Ordinal);
            Assert.DoesNotContain(KohaReturns.MemberCardNumber, entry.AllText, StringComparison.Ordinal);
        });
    }

    private static string RemovedFromCheckin(string name)
    {
        var checkin = KohaReturns.Checkin();
        checkin.Remove(name);
        return checkin.ToJsonString();
    }

    private static string WithItem(JsonObject item)
    {
        var checkin = KohaReturns.Checkin();
        checkin["item"] = item;
        return checkin.ToJsonString();
    }

    private static string WithCheckout(string name, string? value)
    {
        var checkin = KohaReturns.Checkin();
        checkin["checkout"]![name] = value;
        return checkin.ToJsonString();
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<ReturnBookGatewayResult> ReturnAsync(KohaTestHost host, string barcode) =>
        host.Resolve<IReturnBookGateway>()
            .ReturnBookAsync(KohaReturns.Barcode(barcode), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
