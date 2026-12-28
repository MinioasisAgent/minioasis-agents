using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.UseCases;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The checks of brief 022, rules 2, 4, 5, 8, and 9, of brief 037, rules 2 to 5, of brief 051, rule 4, and of brief 052,
/// rule 1, against the test Koha (TS-013). They run the use cases of Application with the Koha integration, as Api
/// does, and skip themselves when the five MINIOASIS_TEST_KOHA_* variables are absent. They create patrons whose
/// surname starts with CHECK022 in the patron type <c>FREE</c>, and for brief 051 in <c>DEPCHECK</c>, whose rules they
/// save (<see cref="TestKohaDepositType"/>), and the charges with <c>POST /patrons/{id}/account/debits</c>; the
/// clean-up returns the books, pays what is left, and deletes the patrons and the titles. Koha's REST API ignores a due
/// date sent with a checkout, so no check can make a late loan, and the nightly job itself is not seen here (brief 037,
/// part 4; brief 051, part 3): the check of brief 037 adds the growing fine of a loan by hand, as the job would, and
/// moves the use cases' clock past the due date.
/// </summary>
[Trait("Category", "TestKoha")]
[Collection(DepositTypeCollection.Name)]
public sealed class FinesTestKohaChecks
{
    private const string PatronType = "FREE";

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Rules_002_and_008_list_the_charges_in_order_with_their_book_and_waive_and_pay_once()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await using var titles = new TestKohaTitles(client);
        var titleId = await titles.CreateRecordAsync("""[{"245":{"ind1":"0","ind2":"0","subfields":[{"a":"CHECK022 Fines title"}]}}]""");
        var itemId = await titles.CreateItemAsync(titleId, "TEST");
        var patron = await CreatePatronAsync(client, patrons);
        var (manual, _) = await AddDebitAsync(client, patron, "MANUAL", 3.5m);
        var (overdue, _) = await AddDebitAsync(client, patron, "OVERDUE", 1.25m, itemId);
        var (enrolment, _) = await AddDebitAsync(client, patron, "ACCOUNT", 3.5m);

        var fines = await host.Resolve<GetPatronFinesUseCase>().ExecuteAsync(new GetPatronFinesRequest(Id(patron)), Cancellation);
        Assert.True(fines.IsSuccess, fines.Error?.Definition.Code);
        Assert.Equal((8.25m, 8.25m, 0m), (fines.Value.Owed, fines.Value.Payable, fines.Value.UnappliedCredit));

        var charges = await ChargesAsync(host, patron);
        Assert.Equal(3, charges.Value!.Total);
        Assert.Equal([Id(enrolment), Id(manual), Id(overdue)], charges.Value.Charges.Select(charge => charge.Id));
        Assert.Equal(["enrolment", "other", "overdue"], charges.Value.Charges.Select(charge => charge.Kind));

        // Brief 037, rule 2: an overdue fine added by hand names no loan, so it is not still on loan and can be waived.
        Assert.All(charges.Value.Charges, charge => Assert.False(charge.StillOnLoan));
        var book = charges.Value.Charges[2];
        Assert.Equal((Id(itemId), "CHECK022 Fines title"), (book.ItemId, book.Title));
        Assert.False(string.IsNullOrEmpty(book.Barcode));

        // Brief 052, rule 1: the charge names the title of its item; the other two name no item and no title.
        Assert.Equal(titleId, book.TitleId);
        Assert.Equal(new string?[] { null, null }, charges.Value.Charges.Take(2).Select(charge => charge.TitleId));

        var waived = await WaiveAsync(host, patron, overdue);
        Assert.True(waived.IsSuccess, waived.Error?.Definition.Code);
        var again = await WaiveAsync(host, patron, overdue);
        Assert.Equal("fines.already_settled", again.Error?.Definition.Code);

        var changed = await PayAsync(host, patron, 8.25m);
        Assert.Equal("fines.amount_changed", changed.Error?.Definition.Code);
        var paid = await PayAsync(host, patron, 7m);
        Assert.True(paid.IsSuccess, paid.Error?.Definition.Code);
        var repeated = await PayAsync(host, patron, 7m);
        Assert.Equal("fines.nothing_owed", repeated.Error?.Definition.Code);
        Assert.Equal(0m, await patrons.BalanceAsync(patron));

        var settled = await ChargesAsync(host, patron);
        Assert.All(settled.Value!.Charges, charge => Assert.Equal(0m, charge.Owed));
        var credits = await host.Resolve<ListPatronCreditsUseCase>()
            .ExecuteAsync(new ListPatronCreditsRequest(Id(patron), "1", "20"), Cancellation);
        Assert.Equal(2, credits.Value!.Total);
        Assert.Equal([("payment", 7m), ("waiver", 1.25m)], credits.Value.Credits.Select(credit => (credit.Kind, credit.Amount)));

        var writes = host.Api.Exchanges.Where(exchange => exchange.Method == HttpMethod.Post && exchange.Uri.AbsolutePath.EndsWith("/account/credits", StringComparison.Ordinal));
        Assert.Equal(2, writes.Count());
    }

    [Fact]
    public async Task Rule_005_koha_answers_404_for_another_patrons_charge_and_for_a_credit_and_nothing_is_waived()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var patron = await CreatePatronAsync(client, patrons);
        var other = await CreatePatronAsync(client, patrons);
        var (othersCharge, _) = await AddDebitAsync(client, other, "MANUAL", 2m);
        await AddDebitAsync(client, patron, "MANUAL", 1m);
        var paid = await PayAsync(host, patron, 1m);
        Assert.True(paid.IsSuccess, paid.Error?.Definition.Code);
        var credit = Assert.Single((await host.Resolve<ListPatronCreditsUseCase>()
            .ExecuteAsync(new ListPatronCreditsRequest(Id(patron), "1", "20"), Cancellation)).Value!.Credits);

        var ofAnother = await WaiveAsync(host, patron, othersCharge);
        var ofCredit = await WaiveAsync(host, patron, int.Parse(credit.Id, CultureInfo.InvariantCulture));

        Assert.Equal("fines.charge_not_found", ofAnother.Error?.Definition.Code);
        Assert.Equal("fines.charge_not_found", ofCredit.Error?.Definition.Code);
        Assert.Equal(2, host.Api.Exchanges.Count(exchange =>
            exchange.Method == HttpMethod.Get && exchange.Uri.AbsolutePath.Contains("/account/debits/", StringComparison.Ordinal)
            && exchange.Status == HttpStatusCode.NotFound));
        Assert.Equal(2m, await patrons.BalanceAsync(other));
    }

    [Fact]
    public async Task Brief_037_rules_2_to_5_and_051_rule_4_the_growing_fine_of_a_loan_is_still_on_loan_cannot_be_waived_makes_the_copy_lost_and_is_not_paid()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await using var titles = new TestKohaTitles(client);
        await using var returns = new TestKohaReturns(client);
        var titleId = await titles.CreateRecordAsync("""[{"245":{"ind1":"0","ind2":"0","subfields":[{"a":"CHECK037 Growing fine title"}]}}]""");
        var itemId = await CreatePricedItemAsync(client, titleId, 10m);
        var patron = await CreatePatronAsync(client, patrons);
        returns.CheckedOut(itemId);
        var (checkoutId, dueAt) = await LendAsync(client, patron, itemId);

        // The growing fine as Koha's nightly job writes it: type OVERDUE, with the loan's checkout_id. Koha gives it the
        // status UNRETURNED (Koha::Account::add_debit).
        var (growing, status) = await AddDebitAsync(client, patron, "OVERDUE", 10m, itemId, checkoutId);
        Assert.Equal("UNRETURNED", status);
        var (manual, _) = await AddDebitAsync(client, patron, "MANUAL", 2.5m);

        // Rule 2: the growing fine is still on loan and is owed, but not payable.
        var charges = await ChargesAsync(host, patron);
        Assert.Equal(
            [(Id(growing), true), (Id(manual), false)],
            charges.Value!.Charges.OrderBy(charge => int.Parse(charge.Id, CultureInfo.InvariantCulture)).Select(charge => (charge.Id, charge.StillOnLoan)));
        var fines = await FinesAsync(host, patron);
        Assert.Equal((12.5m, 2.5m), (fines.Value!.Owed, fines.Value.Payable));

        // Rule 3: the waiver is refused before any write.
        var waived = await WaiveAsync(host, patron, growing);
        Assert.Equal("fines.book_not_returned", waived.Error?.Definition.Code);
        Assert.Equal(0, CreditWrites(host));

        // Rule 4: once the loan is overdue, the copy counts as lost, because the fine has reached the copy's price.
        var later = new LaterTimeProvider(dueAt.AddDays(1) - DateTimeOffset.UtcNow);
        var loans = await host.Create<ListPatronLoansUseCase>(later)
            .ExecuteAsync(new ListPatronLoansRequest(Id(patron)), Cancellation);
        Assert.True(loans.IsSuccess, loans.Error?.Definition.Code);
        var loan = Assert.Single(loans.Value.Loans);
        Assert.Equal((true, true), (loan.Overdue, loan.Lost));
        var title = await host.Create<GetTitleUseCase>(later).ExecuteAsync(new GetTitleRequest(titleId), Cancellation);
        Assert.True(title.IsSuccess, title.Error?.Definition.Code);
        Assert.Equal(["checked_out", "lost"], Assert.Single(title.Value.Copies).Status);

        // Brief 051, rule 4: for a patron of DEPCHECK, whose type holds a fine cap of 16.67 after a save with a book
        // limit of 3, a copy priced above the cap counts as lost when its fine equals the cap, and not one cent below; a
        // copy priced below the cap does not count as lost when its fine equals its price, because the cap is the limit.
        await TestKohaDepositType.EnsureAsync(host, client);
        var saved = await TestKohaDepositType.SaveLimitsAsync(host);
        Assert.True(saved.IsSuccess, saved.Error?.Definition.Code);
        var cappedTitleId = await titles.CreateRecordAsync("""[{"245":{"ind1":"0","ind2":"0","subfields":[{"a":"CHECK051 Capped fine title"}]}}]""");
        var belowCap = await CreatePricedItemAsync(client, cappedTitleId, 20m);
        var atCap = await CreatePricedItemAsync(client, cappedTitleId, 20m);
        var cheap = await CreatePricedItemAsync(client, cappedTitleId, 10m);
        var depositPatron = await CreatePatronAsync(client, patrons, TestKohaDepositType.Code);
        returns.CheckedOut(belowCap);
        returns.CheckedOut(atCap);
        returns.CheckedOut(cheap);
        var (belowCapLoan, belowCapDue) = await LendAsync(client, depositPatron, belowCap);
        var (atCapLoan, atCapDue) = await LendAsync(client, depositPatron, atCap);
        var (cheapLoan, cheapDue) = await LendAsync(client, depositPatron, cheap);
        await AddDebitAsync(client, depositPatron, "OVERDUE", 16.66m, belowCap, belowCapLoan);
        await AddDebitAsync(client, depositPatron, "OVERDUE", 16.67m, atCap, atCapLoan);
        await AddDebitAsync(client, depositPatron, "OVERDUE", 10m, cheap, cheapLoan);
        var latestDue = new[] { belowCapDue, atCapDue, cheapDue }.Max();
        var afterBoth = new LaterTimeProvider(latestDue.AddDays(1) - DateTimeOffset.UtcNow);
        var cappedLoans = await host.Create<ListPatronLoansUseCase>(afterBoth)
            .ExecuteAsync(new ListPatronLoansRequest(Id(depositPatron)), Cancellation);
        Assert.True(cappedLoans.IsSuccess, cappedLoans.Error?.Definition.Code);
        Assert.Equal(
            [(Id(belowCap), true, false), (Id(atCap), true, true), (Id(cheap), true, false)],
            cappedLoans.Value.Loans.OrderBy(loan => int.Parse(loan.ItemId, CultureInfo.InvariantCulture)).Select(loan => (loan.ItemId, loan.Overdue, loan.Lost)));
        var cappedTitle = await host.Create<GetTitleUseCase>(afterBoth).ExecuteAsync(new GetTitleRequest(cappedTitleId), Cancellation);
        Assert.True(cappedTitle.IsSuccess, cappedTitle.Error?.Definition.Code);
        var copies = cappedTitle.Value.Copies.OrderBy(copy => int.Parse(copy.Id, CultureInfo.InvariantCulture)).ToList();
        Assert.Equal([Id(belowCap), Id(atCap), Id(cheap)], copies.Select(copy => copy.Id));
        Assert.Equal([["checked_out"], ["checked_out", "lost"], ["checked_out"]], copies.Select(copy => copy.Status));

        // Rule 5: the payment takes the ordinary charge only, and the growing fine stays owed.
        var changed = await PayAsync(host, patron, 12.5m);
        Assert.Equal("fines.amount_changed", changed.Error?.Definition.Code);
        Assert.Equal("2.50", changed.Error!.Metadata["amount"]);
        var paid = await PayAsync(host, patron, 2.5m);
        Assert.True(paid.IsSuccess, paid.Error?.Definition.Code);
        var after = await ChargesAsync(host, patron);
        Assert.Equal(
            [(Id(growing), 10m), (Id(manual), 0m)],
            after.Value!.Charges.OrderBy(charge => int.Parse(charge.Id, CultureInfo.InvariantCulture)).Select(charge => (charge.Id, charge.Owed)));
        fines = await FinesAsync(host, patron);
        Assert.Equal((10m, 0m, 0m), (fines.Value!.Owed, fines.Value.Payable, fines.Value.UnappliedCredit));
        var repeated = await PayAsync(host, patron, 2.5m);
        Assert.Equal("fines.nothing_owed", repeated.Error?.Definition.Code);
        Assert.Equal(1, CreditWrites(host));
    }

    [Fact]
    public async Task Rule_009_a_charge_shows_its_own_loan_also_when_the_book_is_returned_and_borrowed_again_at_once()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await using var titles = new TestKohaTitles(client);
        await using var returns = new TestKohaReturns(client);
        var titleId = await titles.CreateRecordAsync("""[{"245":{"ind1":"0","ind2":"0","subfields":[{"a":"CHECK022 Loan dates title"}]}}]""");
        var reborrowedItem = await titles.CreateItemAsync(titleId, "TEST");
        var outItem = await titles.CreateItemAsync(titleId, "TEST");
        var patron = await CreatePatronAsync(client, patrons);

        // A charge of a loan that is then returned, and at once a new loan of the same book with a charge of its own.
        // Koha deletes an OVERDUE charge added by hand at a check-in that is not late, so the charges are PROCESSING.
        returns.CheckedOut(reborrowedItem);
        returns.CheckedOut(outItem);
        var (firstLoan, firstDue) = await LendAsync(client, patron, reborrowedItem);
        var (ofFirst, _) = await AddDebitAsync(client, patron, "PROCESSING", 1m, reborrowedItem, firstLoan);
        await returns.ReturnAsync(reborrowedItem);
        var (secondLoan, secondDue) = await LendAsync(client, patron, reborrowedItem);
        var (ofSecond, _) = await AddDebitAsync(client, patron, "PROCESSING", 4m, reborrowedItem, secondLoan);

        // At the check-in Koha moves the loan's number from checkout_id to old_checkout_id.
        var stored = await DebitAsync(client, patron, ofFirst);
        Assert.Equal(JsonValueKind.Null, stored.GetProperty("checkout_id").ValueKind);
        Assert.Equal(firstLoan, stored.GetProperty("old_checkout_id").GetInt32());

        // A charge without loan numbers, of a loan still out, is found by its date.
        var (_, outDue) = await LendAsync(client, patron, outItem);
        var (ofOut, _) = await AddDebitAsync(client, patron, "PROCESSING", 2m, outItem);
        var (enrolment, _) = await AddDebitAsync(client, patron, "ACCOUNT", 3m);

        var charges = await ChargesAsync(host, patron);
        Assert.True(charges.IsSuccess, charges.Error?.Definition.Code);
        var byId = charges.Value.Charges.ToDictionary(charge => charge.Id);

        // The first charge shows the returned first loan, not the second loan of the same book.
        var firstCharge = byId[Id(ofFirst)];
        Assert.NotNull(firstCharge.Loan);
        Assert.Equal(firstDue, firstCharge.Loan.DueDate);
        Assert.NotNull(firstCharge.Loan.CheckinDate);
        Assert.True(firstCharge.Loan.CheckoutDate <= firstCharge.Date);

        var secondCharge = byId[Id(ofSecond)];
        Assert.NotNull(secondCharge.Loan);
        Assert.Equal(secondDue, secondCharge.Loan.DueDate);
        Assert.Null(secondCharge.Loan.CheckinDate);
        Assert.True(secondCharge.Loan.CheckoutDate >= firstCharge.Loan.CheckinDate);

        var outCharge = byId[Id(ofOut)];
        Assert.NotNull(outCharge.Loan);
        Assert.Equal(outDue, outCharge.Loan.DueDate);
        Assert.Null(outCharge.Loan.CheckinDate);
        Assert.True(outCharge.Loan.CheckoutDate <= outCharge.Date);

        Assert.Null(byId[Id(enrolment)].Loan);

        // The clean-up leaves no charge: each is waived here, and the clean-up returns the books.
        foreach (var charge in new[] { ofFirst, ofSecond, ofOut, enrolment })
        {
            var waived = await WaiveAsync(host, patron, charge);
            Assert.True(waived.IsSuccess, waived.Error?.Definition.Code);
        }

        Assert.Equal(0m, await patrons.BalanceAsync(patron));
    }

    /// <summary>A clock that runs ahead of the real one by <paramref name="ahead"/>.</summary>
    private sealed class LaterTimeProvider(TimeSpan ahead) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + ahead;
    }

    private static int CreditWrites(TestKohaHost host) => host.Api.Exchanges.Count(exchange =>
        exchange.Method == HttpMethod.Post && exchange.Uri.AbsolutePath.EndsWith("/account/credits", StringComparison.Ordinal));

    private static Task<ApplicationResult<Application.Fines.Responses.PatronFinesResponse>> FinesAsync(TestKohaHost host, int patron) =>
        host.Resolve<GetPatronFinesUseCase>().ExecuteAsync(new GetPatronFinesRequest(Id(patron)), Cancellation);

    /// <summary>Creates an item of the title with a replacement price, without the application, and returns its number.</summary>
    private static async Task<int> CreatePricedItemAsync(HttpClient client, string titleId, decimal price)
    {
        using var response = await client.PostAsJsonAsync(
            $"biblios/{titleId}/items",
            new
            {
                external_id = TestKohaTitles.UniqueBarcode(),
                home_library_id = TestKohaHost.LibraryId,
                holding_library_id = TestKohaHost.LibraryId,
                item_type_id = "TEST",
                replacement_price = price,
            },
            Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("item_id").GetInt32();
    }

    /// <summary>Lends the item with <c>addCheckout</c> of the official contract, and returns the loan's number and due date-time.</summary>
    private static async Task<(int CheckoutId, DateTimeOffset DueAt)> LendAsync(HttpClient client, int patron, int itemId)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "checkouts")
        {
            Content = JsonContent.Create(new { item_id = itemId, patron_id = patron, library_id = TestKohaHost.LibraryId }),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var response = await client.SendAsync(request, Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var checkout = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        return (
            checkout.GetProperty("checkout_id").GetInt32(),
            DateTimeOffset.Parse(checkout.GetProperty("due_date").GetString()!, CultureInfo.InvariantCulture));
    }

    /// <summary>Reads the debit as Koha stores it, with <c>getPatronDebit</c> of the official contract.</summary>
    private static async Task<JsonElement> DebitAsync(HttpClient client, int patron, int debit)
    {
        using var response = await client.GetAsync($"patrons/{patron}/account/debits/{debit}", Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
    }

    private static string Id(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static Task<ApplicationResult<Application.Fines.Responses.ChargePageResponse>> ChargesAsync(TestKohaHost host, int patron) =>
        host.Resolve<ListPatronChargesUseCase>().ExecuteAsync(new ListPatronChargesRequest(Id(patron), "1", "20"), Cancellation);

    private static Task<ApplicationResult<Application.Fines.Responses.FinesRecordedResponse>> PayAsync(TestKohaHost host, int patron, decimal amount) =>
        host.Resolve<PayFinesUseCase>().ExecuteAsync(new PayFinesRequest(Id(patron), amount), Cancellation);

    private static Task<ApplicationResult<Application.Fines.Responses.FinesRecordedResponse>> WaiveAsync(TestKohaHost host, int patron, int charge) =>
        host.Resolve<WaiveChargeUseCase>().ExecuteAsync(new WaiveChargeRequest(Id(patron), Id(charge)), Cancellation);

    private static async Task<int> CreatePatronAsync(HttpClient client, TestKohaPatrons patrons, string category = PatronType)
    {
        var body = new
        {
            firstname = "Fines",
            surname = $"CHECK022{TestKohaPatrons.Unique()}",
            category_id = category,
            library_id = TestKohaHost.LibraryId,
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, "patrons") { Content = JsonContent.Create(body) };
        request.Headers.Add("x-confirm-not-duplicate", "1");
        using var response = await client.SendAsync(request, Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var patronId = (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("patron_id").GetInt32();
        patrons.Created(patronId);
        return patronId;
    }

    /// <summary>
    /// Adds a charge without the application, and returns its number and Koha's status of it. A second apart, so that
    /// Koha's dates order them.
    /// </summary>
    private static async Task<(int Id, string? Status)> AddDebitAsync(
        HttpClient client,
        int patron,
        string type,
        decimal amount,
        int? itemId = null,
        int? checkoutId = null)
    {
        await Task.Delay(TimeSpan.FromSeconds(1.1), Cancellation);
        using var response = await client.PostAsJsonAsync(
            $"patrons/{patron}/account/debits",
            new Dictionary<string, object?>
            {
                ["type"] = type,
                ["amount"] = amount,
                ["library_id"] = TestKohaHost.LibraryId,
                ["item_id"] = itemId,
                ["checkout_id"] = checkoutId,
            }.Where(pair => pair.Value is not null).ToDictionary(),
            Cancellation);
        Assert.True(response.IsSuccessStatusCode, $"Koha answered {(int)response.StatusCode} to the debit.");
        var debit = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        return (
            debit.GetProperty("account_line_id").GetInt32(),
            debit.TryGetProperty("status", out var status) && status.ValueKind == JsonValueKind.String ? status.GetString() : null);
    }
}
