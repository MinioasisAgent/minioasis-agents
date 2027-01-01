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
               {"account_line_id":153,"debit_type":"OVERDUE","amount":5,"amount_outstanding":4.5,"status":"UNRETURNED","checkout_id":71},
               {"account_line_id":154,"amount":1.5,"amount_outstanding":1.5,"status":null,"checkout_id":null}]}}
            """)));

        var result = await Gateway(host).ReadAccountAsync(KohaLoans.Patron(42), Token);

        Assert.Equal([new OwedCharge(153, "OVERDUE", 4.5m, "UNRETURNED", 71), new OwedCharge(154, null, 1.5m, null, null)], result.OwedCharges);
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
    public async Task Rule_9_finds_for_each_charge_the_patrons_latest_loan_of_its_item_not_after_the_charge()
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
                Checkout(232, "2026-12-12T09:00:00+08:00", "2026-12-26T23:59:00+08:00"),
                Checkout(300, "2026-12-06T09:00:00+08:00", "2026-12-20T23:59:00+08:00"),
                Checkout(400, "2026-12-02T09:00:00+08:00", "2026-12-16T23:59:00+08:00")),
            returned: new JsonArray(
                Checkout(232, "2026-11-01T09:00:00+08:00", "2026-11-15T23:59:00+08:00", "2026-11-14T16:00:00+08:00"),
                Checkout(232, "2026-11-20T09:00:00+08:00", "2026-12-04T23:59:00+08:00", "2026-12-11T10:39:26+08:00"),
                Checkout(300, "2026-11-01T09:00:00+08:00", "2026-11-15T23:59:00+08:00", "2026-11-15T10:00:00+08:00"))));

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

    public static TheoryData<string, bool, HttpStatusCode, string, string> UnusableLoanReads => new()
    {
        { "loans still out unavailable", false, HttpStatusCode.ServiceUnavailable, "{}", "unavailable" },
        { "returned loans unavailable", true, HttpStatusCode.ServiceUnavailable, "{}", "unavailable" },
        { "a loan without a due date", false, HttpStatusCode.OK, """[{"item_id":232,"checkout_date":"2026-12-01T09:00:00+08:00"}]""", "invalid" },
        { "a returned loan without its check-in", true, HttpStatusCode.OK, """[{"item_id":232,"checkout_date":"2026-12-01T09:00:00+08:00","due_date":"2026-12-15T23:59:00+08:00","checkin_date":null}]""", "invalid" },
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
            """[{"account_line_id":170,"amount":-1.25,"amount_outstanding":0,"date":"2026-12-11T10:39:56+08:00","type":"WRITEOFF","internal_note":"Checked in on time."}]"""), 1)));

        var result = await Gateway(host).ListCreditsAsync(KohaLoans.Patron(42), Page(1, 20), Token);

        var credit = Assert.Single(result.Entries);
        Assert.Equal((170, "WRITEOFF", 1.25m, "Checked in on time."), (credit.Id, credit.CreditType, credit.Amount, credit.Note));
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

    [Theory]
    [InlineData("UPGRADE", "27.40", "200 days left: 82.19 \u2212 54.79", """{"type":"UPGRADE","amount":27.40,"library_id":"MAIN","internal_note":"200 days left: 82.19 \u2212 54.79"}""")]
    [InlineData("DEPOSIT_KEPT", "50", "弄坏 \"书\" é", """{"type":"DEPOSIT_KEPT","amount":50,"library_id":"MAIN","internal_note":"弄坏 \"书\" é"}""")]
    [InlineData("ACCOUNT_RENEW", "30", null, """{"type":"ACCOUNT_RENEW","amount":30,"library_id":"MAIN"}""")]
    [InlineData("DEPOSIT", "0.1", null, """{"type":"DEPOSIT","amount":0.1,"library_id":"MAIN"}""")]
    public async Task Briefs_029_and_060_send_one_charge_with_its_note_only_when_it_has_one_and_return_its_number(
        string debitType,
        string amount,
        string? note,
        string expected)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.Created,
            """{"account_line_id":458,"amount":27.4,"amount_outstanding":27.4,"type":"UPGRADE","patron_id":42}""")));

        var id = await Gateway(host).AddChargeAsync(
            KohaLoans.Patron(42), debitType, decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), note, Token);

        Assert.Equal(458, id);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal((HttpMethod.Post, "https://koha.test/api/v1/patrons/42/account/debits"), (request.Method, request.Uri.AbsoluteUri));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), JsonNode.Parse(request.Body!)), request.Body);
    }

    [Theory]
    [InlineData("""{"amount":27.4}""")]
    [InlineData("""{"account_line_id":"458"}""")]
    [InlineData("<html>created</html>")]
    public async Task A_charge_whose_number_cannot_be_read_is_an_invalid_response(string json)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.Created, json)));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(
            () => Gateway(host).AddChargeAsync(KohaLoans.Patron(42), "DEPOSIT", 50m, note: null, Token));

        Assert.Same(KohaErrorDefinitions.InvalidResponse, failure.Failure);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Brief_060_part_3_the_note_of_a_charge_that_koha_refuses_is_not_logged_or_put_in_the_failure()
    {
        const string note = "Mei Ling tore a book";
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.BadRequest, $$"""{"error":"{{note}}"}""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(
            () => Gateway(host).AddChargeAsync(KohaLoans.Patron(42), "DEPOSIT_KEPT", 50m, note, Token));

        Assert.Same(KohaErrorDefinitions.InvalidResponse, failure.Failure);
        Assert.DoesNotContain(note, failure.ToString(), StringComparison.Ordinal);
        Assert.NotEmpty(host.Logs.Entries);
        Assert.All(host.Logs.Entries, entry => Assert.DoesNotContain(note, entry.AllText, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Brief_060_rules_3_and_5_send_one_from_deposit_credit_with_exactly_four_properties_naming_exactly_the_charges()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.Created, "{}")));

        await Gateway(host).TakeFromDepositAsync(KohaLoans.Patron(42), 50m, [153, 458, 459], Token);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal((HttpMethod.Post, "https://koha.test/api/v1/patrons/42/account/credits"), (request.Method, request.Uri.AbsoluteUri));
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""{"credit_type":"FROM_DEPOSIT","amount":50,"account_lines_ids":[153,458,459],"library_id":"MAIN"}"""),
                JsonNode.Parse(request.Body!)),
            request.Body);
    }

    [Fact]
    public async Task Brief_060_rule_1_and_brief_061_rule_2_read_every_deposit_charge_and_correcting_charge_in_one_page_of_all_lines()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, new JsonArray(
            Debit(166, "DEPOSIT", 50m, 0m, itemId: null),
            Debit(167, "DEPOSIT_OUT", 20m, 20m, itemId: null)).ToJsonString())));

        var result = await Gateway(host).ListLedgerChargesAsync(KohaLoans.Patron(42), Token);

        Assert.Equal([(166, "DEPOSIT", 50m, 0m), (167, "DEPOSIT_OUT", 20m, 20m)], result.Select(charge => (charge.Id, charge.DebitType!, charge.Amount, charge.Owed)));
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal("/api/v1/patrons/42/account/debits", request.Uri.AbsolutePath);
        Assert.Equal("""{"type":["DEPOSIT","DEPOSIT_OUT","DONATION","DEPOSIT_KEPT","PAYMENT_REVERSED","WAIVER_REVERSED"]}""", System.Web.HttpUtility.ParseQueryString(request.Uri.Query)["q"]);
        Assert.Equal("-1", System.Web.HttpUtility.ParseQueryString(request.Uri.Query)["_per_page"]);
    }

    [Fact]
    public async Task Brief_060_rule_1_and_brief_061_rule_2_read_every_from_deposit_credit_and_correcting_credit_in_one_page_of_all_lines()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.OK,
            """[{"account_line_id":170,"date":"2026-12-11T10:39:56+08:00","amount":-20.5,"amount_outstanding":0,"type":"FROM_DEPOSIT","internal_note":"Corrects entry 15: Wrong"}]""")));

        var result = await Gateway(host).ListLedgerCreditsAsync(KohaLoans.Patron(42), Token);

        Assert.Equal((170, "FROM_DEPOSIT", 20.5m, "Corrects entry 15: Wrong"), (Assert.Single(result).Id, result[0].CreditType, result[0].Amount, result[0].Note));
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal("/api/v1/patrons/42/account/credits", request.Uri.AbsolutePath);
        Assert.Equal("""{"type":["FROM_DEPOSIT","OUT_REVERSED","DONATION_REVERSED","KEPT_REVERSED"]}""", System.Web.HttpUtility.ParseQueryString(request.Uri.Query)["q"]);
        Assert.Equal("-1", System.Web.HttpUtility.ParseQueryString(request.Uri.Query)["_per_page"]);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""[{"account_line_id":1,"date":"2026-12-11T10:39:56+08:00","amount_outstanding":0,"type":"FROM_DEPOSIT"}]""")]
    public async Task Brief_060_a_list_of_from_deposit_credits_that_cannot_be_used_is_an_invalid_response(string json)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, json)));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => Gateway(host).ListLedgerCreditsAsync(KohaLoans.Patron(42), Token));

        Assert.Same(KohaErrorDefinitions.InvalidResponse, failure.Failure);
    }

    [Theory]
    [InlineData("185 days left", "185 days left")]
    [InlineData("", "")]
    [InlineData(null, null)]
    public async Task Brief_060_part_3_a_charge_carries_kohas_internal_note(string? stored, string? note)
    {
        var debit = Debit(166, "UPGRADE", 50m, 0m, itemId: null);
        debit["internal_note"] = stored;
        using var host = new KohaTestHost(api: Answer(() => WithTotal(KohaResponses.Json(HttpStatusCode.OK, new JsonArray(debit).ToJsonString()), 1)));

        var result = await Gateway(host).ListChargesAsync(KohaLoans.Patron(42), Page(1, 20), Token);

        Assert.Equal(note, Assert.Single(result.Entries).Note);
    }

    [Fact]
    public async Task Rule_5_sends_one_waiver_with_exactly_five_properties_naming_only_the_charge_with_the_reason_as_its_note()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.Created, "{}")));

        await Gateway(host).WaiveAsync(KohaLoans.Patron(42), Charge(153), 1.25m, "还书 \"准时\"", Token);

        var request = Assert.Single(host.Api.Requests);
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""{"credit_type":"WRITEOFF","amount":1.25,"account_lines_ids":[153],"library_id":"MAIN","note":"还书 \"准时\""}"""),
                JsonNode.Parse(request.Body!)),
            request.Body);
    }

    [Fact]
    public async Task Brief_061_rule_3_sends_one_correcting_credit_with_exactly_five_properties_naming_only_the_charge()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.Created, "{}")));

        await Gateway(host).CreditChargeAsync(KohaLoans.Patron(42), "OUT_REVERSED", 30m, 458, "Corrects entry 15: 没有 \"还\"", Token);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal((HttpMethod.Post, "https://koha.test/api/v1/patrons/42/account/credits"), (request.Method, request.Uri.AbsoluteUri));
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse("""{"credit_type":"OUT_REVERSED","amount":30,"account_lines_ids":[458],"library_id":"MAIN","note":"Corrects entry 15: 没有 \"还\""}"""),
                JsonNode.Parse(request.Body!)),
            request.Body);
    }

    [Fact]
    public async Task Brief_061_part_3_reads_the_credit_through_the_patron_and_kohas_404_is_a_credit_not_found()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.OK,
            """{"account_line_id":170,"date":"2026-12-11T10:39:56+08:00","amount":-20.5,"amount_outstanding":0,"type":"PAYMENT","internal_note":null}""")));
        using var missing = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Not found","error_code":"not_found"}""")));

        var credit = await Gateway(host).ReadCreditAsync(KohaLoans.Patron(42), Charge(170), Token);

        Assert.Equal((170, "PAYMENT", 20.5m), (credit!.Id, credit.CreditType, credit.Amount));
        Assert.Equal("https://koha.test/api/v1/patrons/42/account/credits/170", Assert.Single(host.Api.Requests).Uri.AbsoluteUri);
        Assert.Null(await Gateway(missing).ReadCreditAsync(KohaLoans.Patron(42), Charge(170), Token));
    }

    [Fact]
    public async Task Brief_061_the_reason_of_a_correction_that_koha_refuses_is_not_logged_or_put_in_the_failure()
    {
        const string reason = "Mei Ling was in hospital";
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.BadRequest, $$"""{"error":"{{reason}}"}""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(
            () => Gateway(host).CreditChargeAsync(KohaLoans.Patron(42), "OUT_REVERSED", 1m, 153, reason, Token));

        Assert.DoesNotContain(reason, failure.ToString(), StringComparison.Ordinal);
        Assert.NotEmpty(host.Logs.Entries);
        Assert.All(host.Logs.Entries, entry => Assert.DoesNotContain(reason, entry.AllText, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "koha.unavailable")]
    [InlineData(HttpStatusCode.BadRequest, "koha.invalid_response")]
    public async Task A_failed_write_is_translated_and_is_not_sent_again(HttpStatusCode status, string code)
    {
        Func<IPatronAccountGateway, Task>[] writes =
        [
            gateway => gateway.PayChargesAsync(KohaLoans.Patron(42), 5m, [153], Token),
            gateway => gateway.TakeFromDepositAsync(KohaLoans.Patron(42), 5m, [153], Token),
            gateway => gateway.AddChargeAsync(KohaLoans.Patron(42), "DEPOSIT", 5m, note: null, Token),
            gateway => gateway.CreditChargeAsync(KohaLoans.Patron(42), "OUT_REVERSED", 5m, 153, "Corrects entry 15: Wrong", Token),
        ];
        foreach (var write in writes)
        {
            using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"Something went wrong"}""")));

            var failure = await Assert.ThrowsAsync<KohaFailedException>(() => write(Gateway(host)));

            Assert.Equal(code, failure.Failure.Code);
            Assert.Single(host.Api.Requests);
        }
    }

    [Fact]
    public async Task Part_3_the_reason_of_a_waiver_that_koha_refuses_is_not_logged_or_put_in_the_failure()
    {
        const string reason = "Mei Ling was in hospital";
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.BadRequest, $$"""{"error":"{{reason}}"}""")));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => Gateway(host).WaiveAsync(KohaLoans.Patron(42), Charge(153), 1m, reason, Token));

        Assert.DoesNotContain(reason, failure.ToString(), StringComparison.Ordinal);
        Assert.NotEmpty(host.Logs.Entries);
        Assert.All(host.Logs.Entries, entry => Assert.DoesNotContain(reason, entry.AllText, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Koha_that_cannot_be_reached_is_unavailable_and_the_write_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => Gateway(host).WaiveAsync(KohaLoans.Patron(42), Charge(153), 1m, "Checked in on time.", Token));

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

        var pending = Gateway(host).PayChargesAsync(KohaLoans.Patron(42), 5m, [153], CancellationToken.None);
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
        string date = "2026-12-11T10:39:26+08:00") => new()
        {
            ["account_line_id"] = id,
            ["amount"] = amount,
            ["amount_outstanding"] = owed,
            ["date"] = date,
            ["item_id"] = itemId,
            ["type"] = type,
            ["status"] = status,
            ["checkout_id"] = checkoutId,
        };

    /// <summary>A checkout as Koha's <c>listCheckouts</c> writes it; a loan still out has a <c>checkin_date</c> of <c>null</c>.</summary>
    private static JsonObject Checkout(int itemId, string checkoutDate, string dueDate, string? checkinDate = null) => new()
    {
        ["item_id"] = itemId,
        ["patron_id"] = 42,
        ["checkout_date"] = checkoutDate,
        ["due_date"] = dueDate,
        ["checkin_date"] = checkinDate,
    };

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
