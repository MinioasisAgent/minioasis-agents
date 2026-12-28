using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Koha.Tests.Loans.TestDoubles;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;

namespace Minioasis.Koha.Tests.Fines.Adapters;

public sealed class KohaPatronAccountAdapterTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Rule_2_reads_both_totals_and_turns_kohas_negative_credit_total_positive()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.OK,
            """{"balance":4.5,"outstanding_credits":{"lines":[],"total":-0.5},"outstanding_debits":{"lines":[],"total":5}}""")));

        var result = await Gateway(host).ReadAccountAsync(KohaLoans.Patron(42), Token);

        Assert.Equal((5m, 0.5m, 4.5m), (result.Owed, result.UnappliedCredit, result.Balance));
        Assert.Empty(result.OwedCharges);
        Assert.Equal(new Uri("https://koha.test/api/v1/patrons/42/account"), Assert.Single(host.Api.Requests).Uri);
    }

    [Fact]
    public async Task Brief_030_rule_5_and_brief_037_rule_2_read_what_is_still_owed_on_each_outstanding_charge_with_its_status_and_loan()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.OK,
            """
            {"balance":6,"outstanding_credits":{"lines":[],"total":0},
             "outstanding_debits":{"total":6,"lines":[
               {"account_line_id":153,"amount":5,"amount_outstanding":4.5,"status":"UNRETURNED","checkout_id":71},
               {"account_line_id":154,"amount":1.5,"amount_outstanding":1.5,"status":null,"checkout_id":null}]}}
            """)));

        var result = await Gateway(host).ReadAccountAsync(KohaLoans.Patron(42), Token);

        Assert.Equal([new OwedCharge(153, 4.5m, "UNRETURNED", 71), new OwedCharge(154, 1.5m, null, null)], result.OwedCharges);
    }

    [Theory]
    [InlineData("""{"outstanding_credits":{"lines":[],"total":0},"outstanding_debits":{"lines":[],"total":5}}""")]
    [InlineData("""{"balance":5,"outstanding_credits":{"lines":[],"total":0},"outstanding_debits":{"total":5}}""")]
    [InlineData("""{"balance":5,"outstanding_credits":{"lines":[],"total":0},"outstanding_debits":{"total":5,"lines":[{"amount_outstanding":5}]}}""")]
    public async Task Brief_030_an_account_without_its_balance_or_readable_charge_lines_is_an_invalid_response(string json)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, json)));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => Gateway(host).ReadAccountAsync(KohaLoans.Patron(42), Token));

        Assert.Same(KohaErrorDefinitions.InvalidResponse, failure.Failure);
    }

    [Fact]
    public async Task Rule_8_and_brief_052_rule_1_reads_a_page_of_debits_in_kohas_order_and_the_books_that_the_page_names()
    {
        using var host = new KohaTestHost(api: ChargesWith(
            new JsonArray(
                Debit(166, "OVERDUE", 1.5m, 1.5m, itemId: 232),
                Debit(167, "LOST", 20m, 0m, itemId: 300),
                Debit(168, "MANUAL", 3m, 3m, itemId: 232),
                Debit(169, "ACCOUNT", 10m, 0m, itemId: null)),
            31,
            KohaLoans.Items(KohaLoans.Item(232))));

        var result = await Gateway(host).ListChargesAsync(KohaLoans.Patron(42), Page(2, 4), Token);

        Assert.Equal(31, result.Total);
        Assert.Equal([166, 167, 168, 169], result.Entries.Select(charge => charge.Id));
        var first = result.Entries[0];
        Assert.Equal(("OVERDUE", 232, 233, "The Little Prince", "MO-0001", 1.5m, 1.5m), (first.DebitType, first.ItemId, first.TitleId, first.Title, first.Barcode, first.Amount, first.Owed));
        Assert.Equal(TimeSpan.FromHours(8), first.Date.Offset);
        Assert.Equal((300, (int?)null, (string?)null, (string?)null), (result.Entries[1].ItemId, result.Entries[1].TitleId, result.Entries[1].Title, result.Entries[1].Barcode));
        Assert.Equal(((int?)null, (int?)null, (string?)null), (result.Entries[3].ItemId, result.Entries[3].TitleId, result.Entries[3].Title));

        Assert.Equal(4, host.Api.Requests.Count);
        Assert.Equal(
            "https://koha.test/api/v1/patrons/42/account/debits?_page=2&_per_page=4&_order_by=-amount_outstanding,-date,-account_line_id",
            host.Api.Requests[0].Uri.AbsoluteUri);
        var items = host.Api.Requests[1];
        Assert.Equal("""{"item_id":[232,300]}""", System.Web.HttpUtility.ParseQueryString(items.Uri.Query)["q"]);
        Assert.Equal("2", System.Web.HttpUtility.ParseQueryString(items.Uri.Query)["_per_page"]);
        Assert.Equal(["biblio"], items.Headers.GetValues("x-koha-embed"));
    }

    [Fact]
    public async Task Brief_037_rule_5_reads_every_owed_charge_with_its_status_and_loan_in_one_page_of_all_lines()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, new JsonArray(
            Debit(166, "OVERDUE", 4m, 4m, itemId: 232, status: "UNRETURNED", checkoutId: 71),
            Debit(167, "MANUAL", 3m, 2m, itemId: null)).ToJsonString())));

        var result = await Gateway(host).ListOwedChargesAsync(KohaLoans.Patron(42), Token);

        Assert.Equal(
            [(166, 4m, "UNRETURNED", 71), (167, 2m, (string?)null, (int?)null)],
            result.Select(charge => (charge.Id, charge.Owed, charge.Status, charge.CheckoutId)));
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal("/api/v1/patrons/42/account/debits", request.Uri.AbsolutePath);
        Assert.Equal("""{"amount_outstanding":{">":0}}""", System.Web.HttpUtility.ParseQueryString(request.Uri.Query)["q"]);
        Assert.Equal("-1", System.Web.HttpUtility.ParseQueryString(request.Uri.Query)["_per_page"]);
    }

    [Fact]
    public async Task Brief_037_rule_4_reads_every_unreturned_overdue_fine_filtered_by_type_and_status()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, new JsonArray(
            Debit(166, "OVERDUE", 4m, 1m, itemId: 232, status: "UNRETURNED", checkoutId: 71)).ToJsonString())));

        var result = await Gateway(host).ListUnreturnedFinesAsync(KohaLoans.Patron(42), Token);

        var fine = Assert.Single(result);
        Assert.Equal((4m, 71), (fine.Amount, fine.CheckoutId));
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal("/api/v1/patrons/42/account/debits", request.Uri.AbsolutePath);
        Assert.Equal("""{"type":"OVERDUE","status":"UNRETURNED"}""", System.Web.HttpUtility.ParseQueryString(request.Uri.Query)["q"]);
        Assert.Equal("-1", System.Web.HttpUtility.ParseQueryString(request.Uri.Query)["_per_page"]);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""[{"account_line_id":1,"date":"2026-12-11T10:39:56+08:00","amount_outstanding":1,"type":"X"}]""")]
    public async Task Brief_037_a_list_of_all_debits_that_cannot_be_used_is_an_invalid_response(string json)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, json)));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => Gateway(host).ListOwedChargesAsync(KohaLoans.Patron(42), Token));

        Assert.Same(KohaErrorDefinitions.InvalidResponse, failure.Failure);
    }

    [Fact]
    public async Task Brief_037_koha_unavailable_for_the_unreturned_fines_is_unavailable()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.ServiceUnavailable, "{}")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => Gateway(host).ListUnreturnedFinesAsync(KohaLoans.Patron(42), Token));

        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
    }

    [Fact]
    public async Task A_page_without_books_reads_no_items()
    {
        using var host = new KohaTestHost(api: Answer(() => WithTotal(KohaResponses.Json(HttpStatusCode.OK, "[]"), 0)));

        var result = await Gateway(host).ListChargesAsync(KohaLoans.Patron(42), Page(1, 20), Token);

        Assert.Empty(result.Entries);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Brief_052_rule_1_a_charge_whose_book_has_no_title_names_no_title_number()
    {
        using var host = new KohaTestHost(api: ChargesWith(
            new JsonArray(Debit(166, "OVERDUE", 1.5m, 1.5m, itemId: 232)),
            1,
            KohaLoans.Items(KohaLoans.Item(232, title: null))));

        var charge = Assert.Single((await Gateway(host).ListChargesAsync(KohaLoans.Patron(42), Page(1, 20), Token)).Entries);

        Assert.Equal(((int?)null, (string?)null, "MO-0001"), (charge.TitleId, charge.Title, charge.Barcode));
    }

    [Fact]
    public async Task Rule_9_3_without_loan_numbers_finds_the_one_loan_of_the_patron_and_item_that_was_out_at_the_charge()
    {
        using var host = new KohaTestHost(api: ChargesWith(
            new JsonArray(
                Debit(166, "OVERDUE", 1.5m, 1.5m, itemId: 232, date: "2026-12-11T10:39:26+08:00"),
                Debit(167, "PROCESSING", 2m, 2m, itemId: 300, date: "2026-12-06T09:00:00+08:00"),
                Debit(168, "ACCOUNT", 10m, 0m, itemId: null),
                Debit(169, "PROCESSING", 2m, 2m, itemId: 400, date: "2026-12-01T09:00:00+08:00"),
                Debit(170, "LOST", 20m, 20m, itemId: 500)),
            5,
            KohaLoans.Items(KohaLoans.Item(232)),
            stillOut: new JsonArray(
                Checkout(11, 232, "2026-12-12T09:00:00+08:00", "2026-12-26T23:59:00+08:00"),
                Checkout(12, 300, "2026-12-06T09:00:00+08:00", "2026-12-20T23:59:00+08:00"),
                Checkout(13, 400, "2026-12-02T09:00:00+08:00", "2026-12-16T23:59:00+08:00")),
            returned: new JsonArray(
                Checkout(1, 232, "2026-11-01T09:00:00+08:00", "2026-11-15T23:59:00+08:00", "2026-11-14T16:00:00+08:00"),
                Checkout(2, 232, "2026-11-20T09:00:00+08:00", "2026-12-04T23:59:00+08:00", "2026-12-11T10:39:26+08:00"),
                Checkout(3, 300, "2026-11-01T09:00:00+08:00", "2026-11-15T23:59:00+08:00", "2026-11-15T10:00:00+08:00"))));

        var result = await Gateway(host).ListChargesAsync(KohaLoans.Patron(42), Page(1, 20), Token);

        // 166: the returned loan of 20 November, not the older one and not the loan that began after the charge.
        Assert.Equal(
            new ChargeLoan(At("2026-11-20T09:00:00+08:00"), At("2026-12-04T23:59:00+08:00"), At("2026-12-11T10:39:26+08:00")),
            result.Entries[0].Loan);
        Assert.Equal(TimeSpan.FromHours(8), result.Entries[0].Loan!.DueDate.Offset);
        // 167: the loan still out, which began at the same second as the charge, has no check-in.
        Assert.Equal(new ChargeLoan(At("2026-12-06T09:00:00+08:00"), At("2026-12-20T23:59:00+08:00"), null), result.Entries[1].Loan);
        // 168 names no item; 169's only loan began after it; 170's item has no loan of the patron.
        Assert.Equal([null, null, null], result.Entries.Skip(2).Select(charge => charge.Loan));

        var checkouts = host.Api.Requests.Where(request => request.Uri.AbsolutePath == "/api/v1/checkouts").ToList();
        Assert.Equal(2, checkouts.Count);
        Assert.All(checkouts, request =>
        {
            var query = System.Web.HttpUtility.ParseQueryString(request.Uri.Query);
            Assert.Equal("""{"patron_id":42,"item_id":[232,300,400,500]}""", query["q"]);
            Assert.Equal("-1", query["_per_page"]);
        });
        Assert.Equal(
            [null, "true"],
            checkouts.Select(request => System.Web.HttpUtility.ParseQueryString(request.Uri.Query)["checked_in"]));
    }

    /// <summary>
    /// The copy A0006653 as the production data holds it: the patron returned it on 13 July 2025 at 11:52:37 and borrowed
    /// it again at 11:52:45. The fine of RM1.20 names the first loan, 264044, in <c>old_checkout_id</c>; the second loan,
    /// 267708, was returned early. Whether the fine is dated at the check-in or after the second loan began, it shows the
    /// first loan, and its amounts, status, and <c>checkout_id</c> stay as Koha wrote them.
    /// </summary>
    [Theory]
    [InlineData("2025-07-13T11:52:37+08:00")]
    [InlineData("2025-07-13T11:52:50+08:00")]
    [InlineData("2025-07-20T15:00:00+08:00")]
    public async Task Rule_9_1_a_fine_whose_old_checkout_id_names_the_loan_before_a_return_and_reborrow_shows_that_loan(string fineDate)
    {
        using var host = new KohaTestHost(api: ChargesWith(
            new JsonArray(Debit(166, "OVERDUE", 1.2m, 0.7m, itemId: 6653, status: "RETURNED", date: fineDate, oldCheckoutId: 264044)),
            1,
            KohaLoans.Items(KohaLoans.Item(6653)),
            returned: A0006653Loans()));

        var charge = Assert.Single((await Gateway(host).ListChargesAsync(KohaLoans.Patron(42), Page(1, 20), Token)).Entries);

        Assert.Equal(FirstA0006653Loan, charge.Loan);
        Assert.Equal((1.2m, 0.7m, "RETURNED", (int?)null), (charge.Amount, charge.Owed, charge.Status, charge.CheckoutId));
    }

    [Fact]
    public async Task Rule_9_3_a_fine_without_loan_numbers_dated_at_the_check_in_before_a_reborrow_shows_the_returned_loan()
    {
        using var host = new KohaTestHost(api: ChargesWith(
            new JsonArray(Debit(166, "OVERDUE", 1.2m, 1.2m, itemId: 6653, date: "2025-07-13T11:52:37+08:00")),
            1,
            KohaLoans.Items(KohaLoans.Item(6653)),
            returned: A0006653Loans()));

        var charge = Assert.Single((await Gateway(host).ListChargesAsync(KohaLoans.Patron(42), Page(1, 20), Token)).Entries);

        Assert.Equal(FirstA0006653Loan, charge.Loan);
    }

    /// <summary>
    /// A return at 09:00:00 and a new loan of the same copy at 09:00:05 on the same day. Each loan number finds its own
    /// loan whatever the charge's date; a charge without loan numbers dated between the return and the new loan has no
    /// loan, because neither loan was out at that second.
    /// </summary>
    [Fact]
    public async Task Rule_9_a_same_day_return_and_reborrow_keeps_each_charge_on_its_own_loan()
    {
        using var host = new KohaTestHost(api: ChargesWith(
            new JsonArray(
                Debit(166, "PROCESSING", 2m, 2m, itemId: 232, date: "2026-12-10T17:30:00+08:00", oldCheckoutId: 1),
                Debit(167, "OVERDUE", 0.5m, 0.5m, itemId: 232, status: "UNRETURNED", checkoutId: 2, date: "2026-12-10T17:00:00+08:00"),
                Debit(168, "PROCESSING", 1m, 1m, itemId: 232, date: "2026-12-10T09:00:02+08:00")),
            3,
            KohaLoans.Items(KohaLoans.Item(232)),
            stillOut: new JsonArray(Checkout(2, 232, "2026-12-10T09:00:05+08:00", "2026-12-24T23:59:00+08:00")),
            returned: new JsonArray(Checkout(1, 232, "2026-11-20T10:00:00+08:00", "2026-12-04T23:59:00+08:00", "2026-12-10T09:00:00+08:00"))));

        var result = await Gateway(host).ListChargesAsync(KohaLoans.Patron(42), Page(1, 20), Token);

        Assert.Equal(
            new ChargeLoan(At("2026-11-20T10:00:00+08:00"), At("2026-12-04T23:59:00+08:00"), At("2026-12-10T09:00:00+08:00")),
            result.Entries[0].Loan);
        Assert.Equal(new ChargeLoan(At("2026-12-10T09:00:05+08:00"), At("2026-12-24T23:59:00+08:00"), null), result.Entries[1].Loan);
        Assert.Equal(("UNRETURNED", (int?)2), (result.Entries[1].Status, result.Entries[1].CheckoutId));
        Assert.Null(result.Entries[2].Loan);
    }

    /// <summary>
    /// Koha writes date-times at +08:00, so midnight there is 16:00 of the day before in UTC. The dates are compared as
    /// instants: comparing the dates in UTC would also count the loan of item 100 that began one second after its charge,
    /// and comparing the dates at +08:00 would also count the loan of item 200 that began at 23:59:59 on its charge's day.
    /// </summary>
    [Fact]
    public async Task Rule_9_3_compares_date_times_as_instants_around_midnight()
    {
        using var host = new KohaTestHost(api: ChargesWith(
            new JsonArray(
                Debit(166, "PROCESSING", 1m, 1m, itemId: 100, date: "2025-07-12T23:59:59+08:00"),
                Debit(167, "PROCESSING", 1m, 1m, itemId: 200, date: "2025-07-13T00:00:00+08:00")),
            2,
            KohaLoans.Items(KohaLoans.Item(100), KohaLoans.Item(200)),
            stillOut: new JsonArray(
                Checkout(2, 100, "2025-07-13T00:00:00+08:00", "2025-07-27T23:59:59+08:00"),
                Checkout(4, 200, "2025-07-13T23:59:59+08:00", "2025-07-27T23:59:59+08:00")),
            returned: new JsonArray(
                Checkout(1, 100, "2025-07-01T00:00:00+08:00", "2025-07-10T23:59:59+08:00", "2025-07-12T23:59:59+08:00"),
                Checkout(3, 200, "2025-07-01T00:00:00+08:00", "2025-07-10T23:59:59+08:00", "2025-07-13T00:00:00+08:00"))));

        var result = await Gateway(host).ListChargesAsync(KohaLoans.Patron(42), Page(1, 20), Token);

        Assert.Equal(
            new ChargeLoan(At("2025-07-01T00:00:00+08:00"), At("2025-07-10T23:59:59+08:00"), At("2025-07-12T23:59:59+08:00")),
            result.Entries[0].Loan);
        Assert.Equal(
            new ChargeLoan(At("2025-07-01T00:00:00+08:00"), At("2025-07-10T23:59:59+08:00"), At("2025-07-13T00:00:00+08:00")),
            result.Entries[1].Loan);
    }

    [Fact]
    public async Task Rule_9_3_without_loan_numbers_two_loans_out_at_the_charge_leave_the_charge_without_a_loan()
    {
        using var host = new KohaTestHost(api: ChargesWith(
            new JsonArray(Debit(166, "OVERDUE", 1.2m, 1.2m, itemId: 6653, date: "2025-07-13T11:52:37+08:00")),
            1,
            KohaLoans.Items(KohaLoans.Item(6653)),
            stillOut: new JsonArray(Checkout(267708, 6653, "2025-07-13T11:52:37+08:00", "2025-07-27T23:59:59+08:00")),
            returned: new JsonArray(Checkout(264044, 6653, "2025-05-31T10:15:00+08:00", "2025-07-10T23:59:59+08:00", "2025-07-13T11:52:37+08:00"))));

        var charge = Assert.Single((await Gateway(host).ListChargesAsync(KohaLoans.Patron(42), Page(1, 20), Token)).Entries);

        Assert.Null(charge.Loan);
    }

    public static TheoryData<string, int?, int?> ContradictoryLoanNumbers => new()
    {
        { "both loan numbers", 2, 1 },
        { "a loan of another item", null, 5 },
        { "a loan not among the patron's loans", null, 999 },
        { "checkout_id naming a returned loan", 1, null },
        { "old_checkout_id naming a loan still out", null, 2 },
        { "a loan of another patron", null, 7 },
    };

    /// <summary>
    /// Each case would find loan 2 by date, which began before the charge and is still out; a loan number that does not
    /// lead to exactly one loan of the patron and the charge's item leaves the charge without a loan.
    /// </summary>
    [Theory]
    [MemberData(nameof(ContradictoryLoanNumbers))]
    public async Task Rule_9_1_and_9_2_a_loan_number_that_does_not_fit_the_charge_leaves_it_without_a_loan(
        string name,
        int? checkoutId,
        int? oldCheckoutId)
    {
        using var host = new KohaTestHost(api: ChargesWith(
            new JsonArray(
                Debit(166, "PROCESSING", 2m, 2m, itemId: 100, checkoutId: checkoutId, date: "2026-12-05T10:00:00+08:00", oldCheckoutId: oldCheckoutId),
                Debit(167, "PROCESSING", 2m, 2m, itemId: 200, date: "2026-12-05T10:00:00+08:00")),
            2,
            KohaLoans.Items(KohaLoans.Item(100), KohaLoans.Item(200)),
            stillOut: new JsonArray(Checkout(2, 100, "2026-12-02T09:00:00+08:00", "2026-12-16T23:59:00+08:00")),
            returned: new JsonArray(
                Checkout(1, 100, "2026-11-01T09:00:00+08:00", "2026-11-15T23:59:00+08:00", "2026-12-01T09:00:00+08:00"),
                Checkout(5, 200, "2026-11-01T09:00:00+08:00", "2026-11-15T23:59:00+08:00", "2026-12-01T09:00:00+08:00"),
                Checkout(7, 100, "2026-10-01T09:00:00+08:00", "2026-10-15T23:59:00+08:00", "2026-10-10T09:00:00+08:00", patronId: 43))));

        var result = await Gateway(host).ListChargesAsync(KohaLoans.Patron(42), Page(1, 20), Token);

        Assert.True(result.Entries[0].Loan is null, name);
        Assert.Equal((2m, 2m, checkoutId), (result.Entries[0].Amount, result.Entries[0].Owed, result.Entries[0].CheckoutId));
    }

    [Fact]
    public async Task Rule_9_3_without_loan_numbers_another_patrons_loan_is_not_a_candidate()
    {
        using var host = new KohaTestHost(api: ChargesWith(
            new JsonArray(Debit(166, "PROCESSING", 2m, 2m, itemId: 100, date: "2026-12-05T10:00:00+08:00")),
            1,
            KohaLoans.Items(KohaLoans.Item(100)),
            stillOut: new JsonArray(Checkout(2, 100, "2026-12-02T09:00:00+08:00", "2026-12-16T23:59:00+08:00", patronId: 43))));

        var charge = Assert.Single((await Gateway(host).ListChargesAsync(KohaLoans.Patron(42), Page(1, 20), Token)).Entries);

        Assert.Null(charge.Loan);
    }

    public static TheoryData<string, bool, HttpStatusCode, string, string> UnusableLoanReads => new()
    {
        { "loans still out unavailable", false, HttpStatusCode.ServiceUnavailable, "{}", "unavailable" },
        { "returned loans unavailable", true, HttpStatusCode.ServiceUnavailable, "{}", "unavailable" },
        { "a loan without a due date", false, HttpStatusCode.OK, """[{"checkout_id":1,"item_id":232,"checkout_date":"2026-12-01T09:00:00+08:00"}]""", "invalid" },
        { "a returned loan without its check-in", true, HttpStatusCode.OK, """[{"checkout_id":1,"item_id":232,"checkout_date":"2026-12-01T09:00:00+08:00","due_date":"2026-12-15T23:59:00+08:00","checkin_date":null}]""", "invalid" },
        { "a loan without its number", true, HttpStatusCode.OK, """[{"item_id":232,"checkout_date":"2026-12-01T09:00:00+08:00","due_date":"2026-12-15T23:59:00+08:00","checkin_date":"2026-12-10T09:00:00+08:00"}]""", "invalid" },
    };

    [Theory]
    [MemberData(nameof(UnusableLoanReads))]
    public async Task Rule_9_a_failed_read_of_the_loans_fails_the_whole_list(
        string name,
        bool returned,
        HttpStatusCode status,
        string json,
        string failure)
    {
        var debits = new JsonArray(Debit(166, "OVERDUE", 1.5m, 1.5m, itemId: 232));
        using var host = new KohaTestHost(api: (request, cancellationToken) =>
            request.RequestUri!.AbsolutePath.EndsWith("/checkouts", StringComparison.Ordinal)
            && (System.Web.HttpUtility.ParseQueryString(request.RequestUri.Query)["checked_in"] is not null) == returned
                ? Task.FromResult(KohaResponses.Json(status, json))
                : ChargesWith(debits, 1, KohaLoans.Items(KohaLoans.Item(232)))(request, cancellationToken));

        var thrown = await Assert.ThrowsAsync<KohaFailedException>(() => Gateway(host).ListChargesAsync(KohaLoans.Patron(42), Page(1, 20), Token));

        Assert.True(
            thrown.Failure == (failure == "unavailable" ? KohaErrorDefinitions.Unavailable : KohaErrorDefinitions.InvalidResponse),
            name);
    }

    [Fact]
    public async Task Rule_8_reads_a_page_of_credits_newest_first_with_positive_amounts()
    {
        using var host = new KohaTestHost(api: Answer(() => WithTotal(KohaResponses.Json(
            HttpStatusCode.OK,
            """[{"account_line_id":170,"amount":-1.25,"amount_outstanding":0,"date":"2026-12-11T10:39:56+08:00","type":"WRITEOFF"}]"""), 1)));

        var result = await Gateway(host).ListCreditsAsync(KohaLoans.Patron(42), Page(1, 20), Token);

        var credit = Assert.Single(result.Entries);
        Assert.Equal((170, "WRITEOFF", 1.25m), (credit.Id, credit.CreditType, credit.Amount));
        Assert.Equal(
            "https://koha.test/api/v1/patrons/42/account/credits?_page=1&_per_page=20&_order_by=-date,-account_line_id",
            Assert.Single(host.Api.Requests).Uri.AbsoluteUri);
    }

    public static TheoryData<string, string, int?> UnusableLists => new()
    {
        { "no total", "[]", null },
        { "not an array", "{}", 0 },
        { "line without an amount", """[{"account_line_id":1,"date":"2026-12-11T10:39:56+08:00","amount_outstanding":0,"type":"X"}]""", 1 },
        { "date without an offset", """[{"account_line_id":1,"date":"2026-12-11 10:39:56","amount":1,"amount_outstanding":0,"type":"X"}]""", 1 },
    };

    [Theory]
    [MemberData(nameof(UnusableLists))]
    public async Task A_list_answer_that_cannot_be_used_is_an_invalid_response(string name, string json, int? total)
    {
        using var host = new KohaTestHost(api: Answer(() =>
        {
            var response = KohaResponses.Json(HttpStatusCode.OK, json);
            return total is { } count ? WithTotal(response, count) : response;
        }));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => Gateway(host).ListCreditsAsync(KohaLoans.Patron(42), Page(1, 20), Token));

        Assert.True(failure.Failure == KohaErrorDefinitions.InvalidResponse, name);
    }

    [Fact]
    public async Task Rule_5_reads_the_charge_through_the_patron_and_kohas_404_is_a_charge_not_found()
    {
        using var host = new KohaTestHost(api: Answer(() =>
            KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Debit not found","error_code":"not_found"}""")));

        var result = await Gateway(host).ReadChargeAsync(KohaLoans.Patron(42), Charge(153), Token);

        Assert.Null(result);
        Assert.Equal(new Uri("https://koha.test/api/v1/patrons/42/account/debits/153"), Assert.Single(host.Api.Requests).Uri);
    }

    [Fact]
    public async Task Rule_4_sends_one_payment_with_exactly_three_properties()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.Created, "{}")));

        await Gateway(host).PayAsync(KohaLoans.Patron(42), 5.5m, Token);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal((HttpMethod.Post, "https://koha.test/api/v1/patrons/42/account/credits"), (request.Method, request.Uri.AbsoluteUri));
        Assert.True(
            JsonNode.DeepEquals(JsonNode.Parse("""{"credit_type":"PAYMENT","amount":5.5,"library_id":"MAIN"}"""), JsonNode.Parse(request.Body!)),
            request.Body);
    }

    [Fact]
    public async Task Brief_037_rule_5_sends_one_payment_with_exactly_four_properties_naming_exactly_the_charges()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.Created, "{}")));

        await Gateway(host).PayChargesAsync(KohaLoans.Patron(42), 5.5m, [153, 154], Token);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal((HttpMethod.Post, "https://koha.test/api/v1/patrons/42/account/credits"), (request.Method, request.Uri.AbsoluteUri));
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""{"credit_type":"PAYMENT","amount":5.5,"account_lines_ids":[153,154],"library_id":"MAIN"}"""),
                JsonNode.Parse(request.Body!)),
            request.Body);
    }

    [Fact]
    public async Task Rule_5_sends_one_waiver_with_exactly_four_properties_naming_only_the_charge()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.Created, "{}")));

        await Gateway(host).WaiveAsync(KohaLoans.Patron(42), Charge(153), 1.25m, Token);

        var request = Assert.Single(host.Api.Requests);
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""{"credit_type":"WRITEOFF","amount":1.25,"account_lines_ids":[153],"library_id":"MAIN"}"""),
                JsonNode.Parse(request.Body!)),
            request.Body);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "koha.unavailable")]
    [InlineData(HttpStatusCode.BadRequest, "koha.invalid_response")]
    public async Task A_failed_write_is_translated_and_is_not_sent_again(HttpStatusCode status, string code)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"Something went wrong"}""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => Gateway(host).PayAsync(KohaLoans.Patron(42), 5m, Token));

        Assert.Equal(code, failure.Failure.Code);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Koha_that_cannot_be_reached_is_unavailable_and_the_write_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => Gateway(host).WaiveAsync(KohaLoans.Patron(42), Charge(153), 1m, Token));

        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Part_5_the_deadline_expiring_on_a_write_is_unavailable_and_the_write_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaResponses.Json(HttpStatusCode.Created, "{}");
        });

        var pending = Gateway(host).PayAsync(KohaLoans.Patron(42), 5m, CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        Assert.Same(KohaErrorDefinitions.Unavailable, (await Assert.ThrowsAsync<KohaFailedException>(() => pending.WaitAsync(Wait.Limit, Token))).Failure);
        Assert.Single(host.Api.Requests);
    }

    private static JsonObject Debit(
        int id,
        string type,
        decimal amount,
        decimal owed,
        int? itemId,
        string? status = null,
        int? checkoutId = null,
        string date = "2026-12-11T10:39:26+08:00",
        int? oldCheckoutId = null) => new()
        {
            ["account_line_id"] = id,
            ["amount"] = amount,
            ["amount_outstanding"] = owed,
            ["date"] = date,
            ["item_id"] = itemId,
            ["type"] = type,
            ["status"] = status,
            ["checkout_id"] = checkoutId,
            ["old_checkout_id"] = oldCheckoutId,
        };

    /// <summary>
    /// A checkout as Koha's <c>listCheckouts</c> writes it, with its number <paramref name="id"/>; a loan still out has a
    /// <c>checkin_date</c> of <c>null</c>.
    /// </summary>
    private static JsonObject Checkout(int id, int itemId, string checkoutDate, string dueDate, string? checkinDate = null, int patronId = 42) => new()
    {
        ["checkout_id"] = id,
        ["item_id"] = itemId,
        ["patron_id"] = patronId,
        ["checkout_date"] = checkoutDate,
        ["due_date"] = dueDate,
        ["checkin_date"] = checkinDate,
    };

    /// <summary>The first loan of the copy A0006653 in the production example of rule 9.</summary>
    private static readonly ChargeLoan FirstA0006653Loan =
        new(At("2025-05-31T10:15:00+08:00"), At("2025-07-10T23:59:59+08:00"), At("2025-07-13T11:52:37+08:00"));

    /// <summary>The two returned loans of the copy A0006653 (item 6653): 264044, and 267708 that began eight seconds after its return.</summary>
    private static JsonArray A0006653Loans() => new(
        Checkout(267708, 6653, "2025-07-13T11:52:45+08:00", "2025-07-27T23:59:59+08:00", "2025-07-18T16:20:00+08:00"),
        Checkout(264044, 6653, "2025-05-31T10:15:00+08:00", "2025-07-10T23:59:59+08:00", "2025-07-13T11:52:37+08:00"));

    /// <summary>
    /// Answers the page of <paramref name="debits"/>, the <paramref name="items"/>, and the loans of the patron, still
    /// out and returned, which are none unless the test names them.
    /// </summary>
    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> ChargesWith(
        JsonArray debits,
        int total,
        HttpResponseMessage items,
        JsonArray? stillOut = null,
        JsonArray? returned = null) =>
        (request, _) => Task.FromResult(request.RequestUri!.AbsolutePath switch
        {
            var path when path.EndsWith("/items", StringComparison.Ordinal) => items,
            var path when path.EndsWith("/checkouts", StringComparison.Ordinal) => KohaResponses.Json(
                HttpStatusCode.OK,
                (System.Web.HttpUtility.ParseQueryString(request.RequestUri.Query)["checked_in"] is null ? stillOut : returned)?.ToJsonString() ?? "[]"),
            _ => WithTotal(KohaResponses.Json(HttpStatusCode.OK, debits.ToJsonString()), total),
        });

    private static DateTimeOffset At(string value) => DateTimeOffset.Parse(value, System.Globalization.CultureInfo.InvariantCulture);

    private static HttpResponseMessage WithTotal(HttpResponseMessage response, int total)
    {
        response.Headers.Add("X-Total-Count", total.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return response;
    }

    private static ListPage Page(int number, int size) =>
        ListPage.TryCreate(number, size, out var page) ? page : throw new ArgumentOutOfRangeException(nameof(number));

    private static ChargeId Charge(int value) =>
        ChargeId.TryCreate(value.ToString(System.Globalization.CultureInfo.InvariantCulture), out var id) ? id : throw new ArgumentOutOfRangeException(nameof(value));

    private static IPatronAccountGateway Gateway(KohaTestHost host) => host.Resolve<IPatronAccountGateway>();

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());
}
