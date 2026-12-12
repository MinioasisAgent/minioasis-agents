using Microsoft.Extensions.Logging;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Results;
using Minioasis.Koha.Tests.Loans.TestDoubles;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Koha.Tests.Loans.Adapters;

public sealed class KohaCheckOutBookAdapterTests
{
    [Fact]
    public async Task Checks_out_with_three_requests_and_returns_the_loan_at_kohas_offset()
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut());

        var result = await CheckOutAsync(host, 42, "MO-0001");

        Assert.True(result.IsCheckedOut);
        Assert.Equal(232, result.Loan.ItemId.Value);
        Assert.Equal(233, result.Loan.BibliographicRecordId);
        Assert.Equal("MO-0001", result.Loan.Barcode);
        Assert.Equal("The Little Prince", result.Loan.Title);
        Assert.Equal(DateTimeOffset.Parse("2026-12-09T00:21:46+08:00", CultureInfo.InvariantCulture), result.Loan.CheckedOutAt);
        Assert.Equal(TimeSpan.FromHours(8), result.Loan.CheckedOutAt.Offset);
        Assert.Equal(DateTimeOffset.Parse("2026-12-23T23:59:00+08:00", CultureInfo.InvariantCulture), result.Loan.DueAt);
        Assert.Equal(TimeSpan.FromHours(8), result.Loan.DueAt.Offset);
        Assert.Equal(77, result.Loan.LoanId.Value);
        Assert.Equal(0, result.Loan.Renewals);
        Assert.Equal(
            ["GET /api/v1/items", "GET /api/v1/checkouts/availability", "POST /api/v1/checkouts"],
            host.Api.Requests.Select(request => $"{request.Method} {request.Uri.AbsolutePath}"));
    }

    [Fact]
    public async Task Rule_007_3_finds_the_item_by_its_exact_barcode_with_its_title_embedded()
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut());

        await CheckOutAsync(host, 42, "MO 0001+&");

        var request = host.Api.Requests[0];
        Assert.Equal("?external_id=MO%200001%2B%26&_match=exact", request.Uri.Query);
        Assert.Equal(["biblio"], request.Headers.GetValues("x-koha-embed"));
        Assert.Equal("Bearer", request.Authorization?.Scheme);
    }

    [Fact]
    public async Task Rule_007_4_asks_koha_whether_this_patron_may_borrow_this_item()
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut());

        await CheckOutAsync(host, 42, "MO-0001");

        var request = host.Api.Requests[1];
        Assert.Equal("?patron_id=42&item_id=232", request.Uri.Query);
        Assert.Null(request.Body);
    }

    [Fact]
    public async Task Rule_007_5_checks_out_with_only_the_item_and_the_patron_and_without_a_confirmation()
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut());

        await CheckOutAsync(host, 42, "MO-0001");

        var request = host.Api.Requests[2];
        Assert.Equal("", request.Uri.Query);
        Assert.Equal("application/json", request.MediaType);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{"item_id":232,"patron_id":42}"""), JsonNode.Parse(request.Body!)), request.Body);
    }

    [Fact]
    public async Task A_barcode_that_no_item_has_is_item_not_found_and_nothing_else_is_asked()
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut(items: () => KohaLoans.Items()));

        var result = await CheckOutAsync(host, 42, "MO-9999");

        Assert.Equal(CheckOutBookOutcome.ItemNotFound, result.Outcome);
        Assert.Single(host.Api.Requests);
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Fact]
    public async Task Takes_a_missing_barcode_and_title_as_null()
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut(items: () => KohaLoans.Items(KohaLoans.Item(barcode: "", title: null))));

        var result = await CheckOutAsync(host, 42, "MO-0001");

        Assert.True(result.IsCheckedOut);
        Assert.Null(result.Loan.Barcode);
        Assert.Null(result.Loan.Title);
    }

    public static TheoryData<string, string> UnusableItemAnswers => new()
    {
        { "two items", $"[{KohaLoans.Item(232).ToJsonString()},{KohaLoans.Item(233).ToJsonString()}]" },
        { "not an array", KohaLoans.Item().ToJsonString() },
        { "not JSON", "<html>" },
        { "item without a number", """[{"external_id":"MO-0001"}]""" },
        { "item number 0", """[{"item_id":0,"external_id":"MO-0001"}]""" },
        { "item that is not an object", "[232]" },
    };

    [Theory]
    [MemberData(nameof(UnusableItemAnswers))]
    public async Task An_item_answer_that_cannot_be_used_is_an_invalid_response_and_nothing_is_checked_out(string name, string json)
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut(items: () => KohaResponses.Json(HttpStatusCode.OK, json)));

        var result = await CheckOutAsync(host, 42, "MO-0001");

        Assert.True(result.Outcome == CheckOutBookOutcome.InvalidResponse, $"{name}: {result.Outcome}");
        Assert.Single(host.Api.Requests);
    }

    public static TheoryData<string, CheckOutBookOutcome> RefusalCodes => new()
    {
        { "RENEW_ISSUE", CheckOutBookOutcome.AlreadyOnLoan },
        { "NO_MORE_RENEWALS", CheckOutBookOutcome.AlreadyOnLoan },
        { "EXPIRED", CheckOutBookOutcome.PatronExpired },
        { "DEBARRED", CheckOutBookOutcome.PatronBlocked },
        { "USERBLOCKEDOVERDUE", CheckOutBookOutcome.PatronBlocked },
        { "USERBLOCKEDNOENDDATE", CheckOutBookOutcome.PatronBlocked },
        { "USERBLOCKEDWITHENDDATE", CheckOutBookOutcome.PatronBlocked },
        { "CARD_LOST", CheckOutBookOutcome.PatronBlocked },
        { "GNA", CheckOutBookOutcome.PatronBlocked },
        { "DEBT", CheckOutBookOutcome.PatronOwes },
        { "DEBT_GUARANTEES", CheckOutBookOutcome.PatronOwes },
        { "DEBT_GUARANTORS", CheckOutBookOutcome.PatronOwes },
        { "DEBT_LINKED_ACCOUNTS", CheckOutBookOutcome.PatronOwes },
        { "TOO_MANY", CheckOutBookOutcome.TooMany },
        { "ISSUED_TO_ANOTHER", CheckOutBookOutcome.OnLoanToAnother },
        { "RETURN_IMPOSSIBLE", CheckOutBookOutcome.OnLoanToAnother },
        { "RESERVED", CheckOutBookOutcome.Reserved },
        { "RESERVE_WAITING", CheckOutBookOutcome.Reserved },
        { "TRANSFERRED", CheckOutBookOutcome.Reserved },
        { "PROCESSING", CheckOutBookOutcome.Reserved },
        { "RECALLED", CheckOutBookOutcome.Reserved },
        { "NOT_FOR_LOAN", CheckOutBookOutcome.NotForLoan },
        { "NOT_FOR_LOAN_FORCING", CheckOutBookOutcome.NotForLoan },
        { "WTHDRAWN", CheckOutBookOutcome.NotForLoan },
        { "ITEM_LOST", CheckOutBookOutcome.NotForLoan },
        { "RESTRICTED", CheckOutBookOutcome.NotForLoan },
    };

    [Theory]
    [MemberData(nameof(RefusalCodes))]
    public async Task Rule_007_4_each_code_as_a_blocker_or_a_confirmation_refuses_with_its_outcome_and_checks_out_nothing(
        string code,
        CheckOutBookOutcome outcome)
    {
        using var blocked = new KohaTestHost(api: KohaLoans.CheckingOut(availability: () => KohaLoans.Availability(blockers: new JsonObject { [code] = 1 })));
        using var confirm = new KohaTestHost(api: KohaLoans.CheckingOut(availability: () => KohaLoans.Availability(confirms: new JsonObject { [code] = 1 })));

        Assert.Equal(outcome, (await CheckOutAsync(blocked, 42, "MO-0001")).Outcome);
        Assert.Equal(outcome, (await CheckOutAsync(confirm, 42, "MO-0001")).Outcome);
        Assert.DoesNotContain(blocked.Api.Requests.Concat(confirm.Api.Requests), request => request.Method == HttpMethod.Post);
    }

    // One case for each pair of neighbouring rows, the lower row's code first, so that swapping any two neighbouring
    // rows, or moving a row past its neighbour, makes a case fail.
    [Theory]
    [InlineData(new[] { "EXPIRED", "RENEW_ISSUE" }, CheckOutBookOutcome.AlreadyOnLoan)]
    [InlineData(new[] { "DEBARRED", "EXPIRED" }, CheckOutBookOutcome.PatronExpired)]
    [InlineData(new[] { "DEBT", "GNA" }, CheckOutBookOutcome.PatronBlocked)]
    [InlineData(new[] { "TOO_MANY", "DEBT_GUARANTEES" }, CheckOutBookOutcome.PatronOwes)]
    [InlineData(new[] { "ISSUED_TO_ANOTHER", "TOO_MANY" }, CheckOutBookOutcome.TooMany)]
    [InlineData(new[] { "RESERVED", "RETURN_IMPOSSIBLE" }, CheckOutBookOutcome.OnLoanToAnother)]
    [InlineData(new[] { "NOT_FOR_LOAN", "RESERVE_WAITING" }, CheckOutBookOutcome.Reserved)]
    [InlineData(new[] { "TOO_MANY", "EXPIRED" }, CheckOutBookOutcome.PatronExpired)]
    [InlineData(new[] { "ISSUED_TO_ANOTHER", "RENEW_ISSUE" }, CheckOutBookOutcome.AlreadyOnLoan)]
    [InlineData(new[] { "ITEM_LOST", "RESERVED", "DEBT" }, CheckOutBookOutcome.PatronOwes)]
    [InlineData(new[] { "AGE_RESTRICTION", "NOT_FOR_LOAN" }, CheckOutBookOutcome.NotForLoan)]
    public async Task Rule_007_4_with_several_codes_the_first_row_of_the_table_decides(string[] codes, CheckOutBookOutcome outcome)
    {
        var blockers = new JsonObject();
        foreach (var code in codes)
        {
            blockers[code] = 1;
        }

        using var host = new KohaTestHost(api: KohaLoans.CheckingOut(availability: () => KohaLoans.Availability(blockers: blockers.DeepClone().AsObject())));

        Assert.Equal(outcome, (await CheckOutAsync(host, 42, "MO-0001")).Outcome);
    }

    [Fact]
    public async Task Rule_007_4_codes_of_no_row_are_a_refusal_with_every_code_of_both_lists_sorted()
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut(availability: () => KohaLoans.Availability(
            blockers: new JsonObject { ["NO_RESERVE_ON_SITE"] = 1, ["AGE_RESTRICTION"] = "12" },
            confirms: new JsonObject { ["BIBLIO_ALREADY_ISSUED"] = 1, ["AGE_RESTRICTION"] = "12" })));

        var result = await CheckOutAsync(host, 42, "MO-0001");

        Assert.Equal(CheckOutBookOutcome.Refused, result.Outcome);
        Assert.Equal(["AGE_RESTRICTION", "BIBLIO_ALREADY_ISSUED", "NO_RESERVE_ON_SITE"], result.Reasons);
        Assert.DoesNotContain(host.Api.Requests, request => request.Method == HttpMethod.Post);
    }

    /// <summary>
    /// Koha puts data beside the codes, such as the other borrower's name. Such keys are not codes: they choose no
    /// outcome, are not reasons, and appear in no log line.
    /// </summary>
    [Fact]
    public async Task Rule_007_4_keys_that_are_not_codes_are_ignored_and_never_logged()
    {
        using var data = new KohaTestHost(api: KohaLoans.CheckingOut(availability: () => KohaLoans.Availability(
            confirms: new JsonObject
            {
                ["ISSUED_TO_ANOTHER"] = 1,
                ["issued_firstname"] = KohaLoans.OtherBorrowerName,
                ["issued_cardnumber"] = "998877",
            })));
        using var dataOnly = new KohaTestHost(api: KohaLoans.CheckingOut(availability: () => KohaLoans.Availability(
            confirms: new JsonObject { ["resfirstname"] = KohaLoans.OtherBorrowerName, ["Issued_To"] = 1, ["X1"] = 1 })));

        Assert.Equal(CheckOutBookOutcome.OnLoanToAnother, (await CheckOutAsync(data, 42, "MO-0001")).Outcome);
        Assert.True((await CheckOutAsync(dataOnly, 42, "MO-0001")).IsCheckedOut);
        var logs = string.Join('\n', data.Logs.Entries.Concat(dataOnly.Logs.Entries).Select(entry => entry.AllText));
        Assert.DoesNotContain(KohaLoans.OtherBorrowerName, logs, StringComparison.Ordinal);
        Assert.DoesNotContain("998877", logs, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Rule_007_4_warnings_alone_do_not_stop_the_loan()
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut(availability: () => KohaLoans.Availability(
            warnings: new JsonObject { ["ITEM_LOST"] = "lost", ["PREVISSUE"] = 1 })));

        var result = await CheckOutAsync(host, 42, "MO-0001");

        Assert.True(result.IsCheckedOut);
    }

    public static TheoryData<string, string> UnusableAvailabilityAnswers => new()
    {
        { "no blockers", """{"confirms":{},"warnings":{}}""" },
        { "no confirms", """{"blockers":{},"warnings":{}}""" },
        { "blockers that are a list", """{"blockers":["EXPIRED"],"confirms":{}}""" },
        { "not an object", "[]" },
        { "not JSON", "<html>" },
    };

    [Theory]
    [MemberData(nameof(UnusableAvailabilityAnswers))]
    public async Task An_availability_answer_that_cannot_be_used_is_an_invalid_response_and_nothing_is_checked_out(string name, string json)
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut(availability: () => KohaResponses.Json(HttpStatusCode.OK, json)));

        var result = await CheckOutAsync(host, 42, "MO-0001");

        Assert.True(result.Outcome == CheckOutBookOutcome.InvalidResponse, $"{name}: {result.Outcome}");
        Assert.DoesNotContain(host.Api.Requests, request => request.Method == HttpMethod.Post);
    }

    [Theory]
    [InlineData(HttpStatusCode.PreconditionFailed, """{"error":"Confirmation error"}""")]
    [InlineData(HttpStatusCode.Conflict, """{"error":"Duplicate checkout"}""")]
    [InlineData(HttpStatusCode.Forbidden, """{"error":"Checkout not authorized ()"}""")]
    [InlineData(HttpStatusCode.Forbidden, """{"error":"Checkout not authorized (issued_borrowernumber)"}""")]
    public async Task Rule_007_6_a_refusal_of_the_write_without_codes_is_a_refusal_without_reasons(HttpStatusCode status, string json)
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut(checkout: () => KohaResponses.Json(status, json)));

        var result = await CheckOutAsync(host, 42, "MO-0001");

        Assert.Equal(CheckOutBookOutcome.Refused, result.Outcome);
        Assert.Empty(result.Reasons);
        Assert.Single(host.Api.Requests, request => request.Method == HttpMethod.Post);
    }

    [Fact]
    public async Task Rule_007_6_a_403_checkout_not_authorized_is_a_refusal_with_the_codes_in_its_parentheses()
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut(checkout: () =>
            KohaLoans.Error(HttpStatusCode.Forbidden, "Checkout not authorized (TOO_MANY EXPIRED TOO_MANY)")));

        var result = await CheckOutAsync(host, 42, "MO-0001");

        Assert.Equal(CheckOutBookOutcome.Refused, result.Outcome);
        Assert.Equal(["EXPIRED", "TOO_MANY"], result.Reasons);
    }

    [Theory]
    [InlineData("""{"error":"Authorization failure. Missing required permission(s).","required_permissions":{"circulate":"circulate_remaining_permissions"}}""")]
    [InlineData("""{"error":"Checkout not authorized"}""")]
    [InlineData("<html>")]
    public async Task Rule_007_6_any_other_403_of_the_write_is_an_authentication_failure(string json)
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut(checkout: () => KohaResponses.Json(HttpStatusCode.Forbidden, json)));

        var result = await CheckOutAsync(host, 42, "MO-0001");

        Assert.Equal(CheckOutBookOutcome.AuthenticationFailed, result.Outcome);
    }

    public static TheoryData<string, string> UnusableCheckoutAnswers => new()
    {
        { "no due date", """{"checkout_id":77,"item_id":232,"checkout_date":"2026-12-09T00:21:46+08:00"}""" },
        { "due date without an offset", """{"checkout_id":77,"checkout_date":"2026-12-09T00:21:46+08:00","due_date":"2026-12-23T23:59:00"}""" },
        { "checkout date that is a date only", """{"checkout_id":77,"checkout_date":"2026-12-09","due_date":"2026-12-23T23:59:00+08:00"}""" },
        { "not JSON", "<html>" },
        { "no renewal count", """{"checkout_id":77,"checkout_date":"2026-12-09T00:21:46+08:00","due_date":"2026-12-23T23:59:00+08:00"}""" },
        { "no checkout number", """{"checkout_date":"2026-12-09T00:21:46+08:00","due_date":"2026-12-23T23:59:00+08:00","renewals_count":0}""" },
    };

    [Theory]
    [MemberData(nameof(UnusableCheckoutAnswers))]
    public async Task A_201_that_cannot_be_read_is_an_invalid_response_that_says_the_book_is_checked_out(string name, string json)
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut(checkout: () => KohaResponses.Json(HttpStatusCode.Created, json)));

        var result = await CheckOutAsync(host, 42, "MO-0001");

        Assert.True(result.Outcome == CheckOutBookOutcome.InvalidResponse, $"{name}: {result.Outcome}");
        Assert.Contains(host.Logs.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains("The book is checked out", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Accepts_a_date_time_in_utc_written_with_z()
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut(checkout: () =>
            KohaLoans.Created(KohaLoans.Checkout(checkoutDate: "2026-12-08T16:21:46Z", dueDate: "2026-12-23T15:59:00Z"))));

        var result = await CheckOutAsync(host, 42, "MO-0001");

        Assert.True(result.IsCheckedOut);
        Assert.Equal(TimeSpan.Zero, result.Loan.DueAt.Offset);
    }

    public enum Step
    {
        Items,
        Availability,
        Checkout,
    }

    [Theory]
    [InlineData(Step.Items, HttpStatusCode.InternalServerError, CheckOutBookOutcome.Unavailable)]
    [InlineData(Step.Items, HttpStatusCode.BadRequest, CheckOutBookOutcome.InvalidResponse)]
    [InlineData(Step.Items, HttpStatusCode.Forbidden, CheckOutBookOutcome.AuthenticationFailed)]
    [InlineData(Step.Availability, HttpStatusCode.InternalServerError, CheckOutBookOutcome.Unavailable)]
    [InlineData(Step.Availability, HttpStatusCode.ServiceUnavailable, CheckOutBookOutcome.Unavailable)]
    [InlineData(Step.Availability, HttpStatusCode.NotFound, CheckOutBookOutcome.InvalidResponse)]
    [InlineData(Step.Availability, HttpStatusCode.Forbidden, CheckOutBookOutcome.AuthenticationFailed)]
    [InlineData(Step.Checkout, HttpStatusCode.InternalServerError, CheckOutBookOutcome.Unavailable)]
    [InlineData(Step.Checkout, HttpStatusCode.TooManyRequests, CheckOutBookOutcome.Unavailable)]
    [InlineData(Step.Checkout, HttpStatusCode.NotFound, CheckOutBookOutcome.InvalidResponse)]
    [InlineData(Step.Checkout, HttpStatusCode.OK, CheckOutBookOutcome.InvalidResponse)]
    public async Task Rule_007_10_a_failed_answer_of_any_request_is_translated_as_in_brief_001(Step step, HttpStatusCode status, CheckOutBookOutcome outcome)
    {
        Func<HttpResponseMessage> failure = () => KohaResponses.Json(status, """{"error":"Something went wrong","error_code":"internal_server_error"}""");
        using var host = new KohaTestHost(api: step switch
        {
            Step.Items => KohaLoans.CheckingOut(items: failure),
            Step.Availability => KohaLoans.CheckingOut(availability: failure),
            _ => KohaLoans.CheckingOut(checkout: failure),
        });

        var result = await CheckOutAsync(host, 42, "MO-0001");

        Assert.Equal(outcome, result.Outcome);
        Assert.Equal((int)step + 1, host.Api.Requests.Count);
        var logged = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Equal(new[] { "listItems", "availabilityCheckouts", "addCheckout" }[(int)step], logged.Values["KohaOperation"]);
    }

    [Theory]
    [InlineData(Step.Items)]
    [InlineData(Step.Availability)]
    [InlineData(Step.Checkout)]
    public async Task Rule_007_10_a_connection_failure_of_any_request_is_unavailable(Step step)
    {
        var calls = 0;
        using var host = new KohaTestHost(api: (request, token) =>
            Interlocked.Increment(ref calls) == (int)step + 1
                ? KohaResponses.ConnectionFailure()
                : KohaLoans.CheckingOut()(request, token));

        var result = await CheckOutAsync(host, 42, "MO-0001");

        Assert.Equal(CheckOutBookOutcome.Unavailable, result.Outcome);
    }

    /// <summary>Part 5: the write is sent once, and its timeout is reported, never repeated (EX-010).</summary>
    [Fact]
    public async Task Part_007_5_a_write_that_passes_the_deadline_is_unavailable_and_is_not_sent_again()
    {
        var checkingOut = KohaLoans.CheckingOut();
        using var host = new KohaTestHost(api: async (request, token) =>
        {
            if (request.Method == HttpMethod.Post)
            {
                await Task.Delay(Timeout.Infinite, token);
            }

            return await checkingOut(request, token);
        });

        var pending = host.Resolve<ICheckOutBookGateway>().CheckOutBookAsync(KohaLoans.Patron(42), KohaLoans.Barcode("MO-0001"), CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 3);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var result = await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
        Assert.Equal(CheckOutBookOutcome.Unavailable, result.Outcome);
        Assert.Single(host.Api.Requests, request => request.Method == HttpMethod.Post);
    }

    [Fact]
    public async Task Part_007_5_a_401_to_the_write_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut(checkout: () => KohaResponses.Status(HttpStatusCode.Unauthorized)));

        var result = await CheckOutAsync(host, 42, "MO-0001");

        Assert.Equal(CheckOutBookOutcome.AuthenticationFailed, result.Outcome);
        Assert.Single(host.Api.Requests, request => request.Method == HttpMethod.Post);
    }

    [Fact]
    public async Task Lets_the_callers_cancellation_travel_up_and_logs_no_failure()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaLoans.Items(KohaLoans.Item());
        });
        using var caller = new CancellationTokenSource();

        var pending = host.Resolve<ICheckOutBookGateway>().CheckOutBookAsync(KohaLoans.Patron(42), KohaLoans.Barcode("MO-0001"), caller.Token);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        await caller.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Fact]
    public async Task Logs_no_barcode_and_no_title()
    {
        using var host = new KohaTestHost(api: KohaLoans.CheckingOut(
            items: () => KohaLoans.Items(KohaLoans.Item(barcode: "MO-DISTINCT-77", title: "A Distinctive Title")),
            checkout: () => KohaResponses.Status(HttpStatusCode.InternalServerError)));

        await CheckOutAsync(host, 42, "MO-DISTINCT-77");

        var logs = string.Join('\n', host.Logs.Entries.Select(entry => entry.AllText));
        Assert.DoesNotContain("MO-DISTINCT-77", logs, StringComparison.Ordinal);
        Assert.DoesNotContain("Distinctive", logs, StringComparison.Ordinal);
    }

    private static Task<CheckOutBookGatewayResult> CheckOutAsync(KohaTestHost host, int patronId, string barcode) =>
        host.Resolve<ICheckOutBookGateway>()
            .CheckOutBookAsync(KohaLoans.Patron(patronId), KohaLoans.Barcode(barcode), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
