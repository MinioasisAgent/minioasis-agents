using Microsoft.Extensions.Logging;
using Minioasis.Application.Returns.Abstractions;
using Minioasis.Application.Returns.Models;
using Minioasis.Application.Returns.Outcomes;
using Minioasis.Application.Returns.Results;
using Minioasis.Application.Shared.Errors;
using Minioasis.Koha.Tests.Returns.TestDoubles;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using Minioasis.Koha.Tests.Titles.TestDoubles;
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
    public async Task Rule_008_3_a_200_is_the_return_with_the_book_the_patron_and_kohas_date_times()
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
        var patron = book.Patron!;
        Assert.Equal((42, KohaReturns.PatronCardNumber, KohaReturns.PatronFirstName, "Tan"), (patron.Id.Value, patron.CardNumber, patron.FirstName, patron.LastName));
        Assert.Null(book.Reservation);
    }

    [Fact]
    public async Task Rule_008_5_a_return_without_a_patron_has_no_patron()
    {
        var checkin = KohaReturns.Checkin();
        checkin["checkout"] = KohaReturns.Checkout(patron: null);
        using var host = new KohaTestHost(api: Answer(() => KohaReturns.Ok(checkin.DeepClone())));

        var result = await ReturnAsync(host, "MO-0001");

        Assert.True(result.IsReturned);
        Assert.Null(result.Book.Patron);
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

    [Theory]
    [InlineData("""{"blocked_withdrawn":1}""")]
    [InlineData("""{"blocked_lost":1,"blocked_withdrawn":1}""")]
    public async Task Rule_055_5_a_403_checkin_blocked_with_blocked_withdrawn_is_withdrawn_without_a_warning(string blockers)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.Forbidden,
            $$"""{"error":"Checkin blocked","error_code":"checkin_blocked","blockers":{{blockers}},"checkin_id":49}""")));

        var result = await ReturnAsync(host, "MO-0001");

        Assert.Equal(ReturnBookOutcome.Withdrawn, result.Outcome);
        Assert.Single(host.Api.Requests);
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Fact]
    public async Task Rules_008_3_and_055_5_any_other_403_checkin_blocked_is_refused_and_logs_kohas_code()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.Forbidden,
            """{"error":"Checkin blocked","error_code":"checkin_blocked","blockers":{"blocked_lost":1},"checkin_id":49}""")));

        var result = await ReturnAsync(host, "MO-0001");

        Assert.Equal(ReturnBookOutcome.Refused, result.Outcome);
        var logged = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Equal("checkin_blocked", logged.Values["KohaErrorCode"]);
        Assert.Equal("blocked_lost", logged.Values["KohaReasons"]);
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
    [InlineData(HttpStatusCode.Forbidden, """{"error":"Authorization failure. Missing required permission(s).","required_permissions":{"circulate":"circulate_remaining_permissions"}}""", "koha.authentication_failed")]
    [InlineData(HttpStatusCode.InternalServerError, """{"error":"Something went wrong","error_code":"checkin_failed"}""", "koha.unavailable")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "{}", "koha.unavailable")]
    [InlineData(HttpStatusCode.NotFound, """{"error":"Not found"}""", "koha.invalid_response")]
    [InlineData(HttpStatusCode.PreconditionFailed, """{"error_code":"confirmation_required","confirms":{}}""", "koha.invalid_response")]
    [InlineData(HttpStatusCode.Conflict, """{"error_code":"item_without_barcode"}""", "koha.invalid_response")]
    [InlineData(HttpStatusCode.BadRequest, """{"error_code":"missing_item_identifier"}""", "koha.invalid_response")]
    public async Task Rule_008_3_every_other_answer_is_translated_as_in_brief_001_and_not_sent_again(
        HttpStatusCode status,
        string json,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, json)));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => ReturnAsync(host, "MO-0001"));

        Assert.Equal(code, failure.Failure.Code);
        Assert.Single(host.Api.Requests);
        var logged = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains($"status {(int)status}", logged.Message, StringComparison.Ordinal);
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

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => ReturnAsync(host, "MO-0001"));

        Assert.True(failure.Failure == KohaErrorDefinitions.InvalidResponse, $"{name}: {failure.Failure.Code}");
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Part_008_5_a_connection_failure_is_unavailable_and_not_sent_again()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => ReturnAsync(host, "MO-0001"));

        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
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

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
        Assert.Single(host.Api.Requests);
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
                    ["blockers"] = new JsonObject { ["wrong_branch"] = new JsonObject { ["wrong_branch"] = KohaReturns.PatronFirstName } },
                }.ToJsonString()),
            KohaResponses.Json(HttpStatusCode.InternalServerError, $$"""{"error":"{{KohaReturns.PatronCardNumber}}"}"""),
        ]);
        using var host = new KohaTestHost(api: Answer(answers.Dequeue));

        await Assert.ThrowsAsync<KohaFailedException>(() => ReturnAsync(host, "MO-0001"));
        await ReturnAsync(host, "MO-0001");
        await Assert.ThrowsAsync<KohaFailedException>(() => ReturnAsync(host, "MO-0001"));

        Assert.NotEmpty(host.Logs.Entries);
        Assert.All(host.Logs.Entries, entry =>
        {
            Assert.DoesNotContain(KohaReturns.PatronFirstName, entry.AllText, StringComparison.Ordinal);
            Assert.DoesNotContain(KohaReturns.PatronCardNumber, entry.AllText, StringComparison.Ordinal);
        });
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("0", false)]
    [InlineData("1", true)]
    [InlineData("2", true)]
    public async Task Rule_044_2_the_return_is_damaged_when_the_embedded_item_has_a_damaged_status_other_than_0(string? damagedStatus, bool damaged)
    {
        var checkin = KohaReturns.Checkin();
        if (damagedStatus is not null)
        {
            checkin["item"]!["damaged_status"] = JsonNode.Parse(damagedStatus);
        }

        using var host = new KohaTestHost(api: Answer(() => KohaReturns.Ok(checkin.DeepClone())));

        var result = await ReturnAsync(host, "MO-0001");

        Assert.Equal(damaged, result.Book!.Damaged);
    }

    public static TheoryData<string, string, bool, bool> FoundCopies => new()
    {
        { "on loan, not damaged", """{"checked_out_date":"2026-12-09","damaged_status":0}""", true, false },
        { "on loan, damaged", """{"checked_out_date":"2026-12-09","damaged_status":1}""", true, true },
        { "not on loan, not damaged", """{"checked_out_date":null,"damaged_status":0}""", false, false },
        { "not on loan, damaged", """{"checked_out_date":null,"damaged_status":2}""", false, true },
    };

    [Theory]
    [MemberData(nameof(FoundCopies))]
    public async Task Rule_044_4_and_5_the_copy_is_found_by_its_exact_barcode_with_its_title_its_loan_and_its_damage(
        string name,
        string fields,
        bool onLoan,
        bool damaged)
    {
        var item = KohaReturns.Item();
        foreach (var field in JsonNode.Parse(fields)!.AsObject())
        {
            item[field.Key] = field.Value?.DeepClone();
        }

        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, new JsonArray(item.DeepClone()).ToJsonString())));

        var copy = await FindAsync(host, "MO 0001+&");

        Assert.True(copy is not null, name);
        Assert.Equal((233, 232, onLoan, damaged), (copy.TitleId.Value, copy.ItemId.Value, copy.OnLoan, copy.Damaged));
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("/api/v1/items", request.Uri.AbsolutePath);
        Assert.Equal("?external_id=MO%200001%2B%26&_match=exact", request.Uri.Query);
        Assert.Equal(["biblio"], request.Headers.GetValues("x-koha-embed"));
    }

    [Fact]
    public async Task Rule_044_4_no_item_with_the_barcode_is_no_copy()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, "[]")));

        Assert.Null(await FindAsync(host, "MO-0001"));
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, "{}", "koha.unavailable")]
    [InlineData(HttpStatusCode.OK, "{}", "koha.invalid_response")]
    [InlineData(HttpStatusCode.OK, """[{"item_id":232,"external_id":"MO-0001","biblio":null}]""", "koha.invalid_response")]
    public async Task Rule_044_4_a_failed_or_unusable_answer_to_the_find_is_a_failure(HttpStatusCode status, string json, string code)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, json)));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => FindAsync(host, "MO-0001"));

        Assert.Equal(code, failure.Failure.Code);
    }

    [Fact]
    public async Task Rule_044_3_the_mark_is_one_put_with_only_damaged_status_1()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, KohaReturns.Item().ToJsonString())));

        await MarkAsync(host);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/biblios/233/items/232"), request.Uri);
        Assert.Equal("application/json", request.MediaType);
        var body = JsonNode.Parse(request.Body!);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{ "damaged_status": 1 }"""), body), body?.ToJsonString());
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "koha.unavailable")]
    [InlineData(HttpStatusCode.NotFound, "koha.invalid_response")]
    [InlineData(HttpStatusCode.BadRequest, "koha.invalid_response")]
    public async Task Rule_044_3_a_failed_mark_is_a_failure_and_is_sent_once(HttpStatusCode status, string code)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"x"}""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => MarkAsync(host));

        Assert.Equal(code, failure.Failure.Code);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_044_3_a_mark_that_passes_the_deadline_is_unavailable_and_not_sent_again()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaResponses.Json(HttpStatusCode.OK, "{}");
        });

        var pending = host.Resolve<IReturnBookGateway>()
            .MarkCopyDamagedAsync(KohaTitles.Id(233), KohaTitles.CopyId(232), CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
        Assert.Single(host.Api.Requests);
    }

    private static Task<CopyToReturn?> FindAsync(KohaTestHost host, string barcode) =>
        host.Resolve<IReturnBookGateway>()
            .FindCopyAsync(KohaReturns.Barcode(barcode), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

    private static Task MarkAsync(KohaTestHost host) =>
        host.Resolve<IReturnBookGateway>()
            .MarkCopyDamagedAsync(KohaTitles.Id(233), KohaTitles.CopyId(232), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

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
