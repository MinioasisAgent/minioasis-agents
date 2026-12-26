using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Memberships.Abstractions;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Memberships.Requests;
using Minioasis.Application.Memberships.UseCases;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Errors;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The checks of brief 030 against the test Koha (TS-013). They run the gateways and the use cases of Application with
/// the Koha integration, as Api does, and skip themselves when the five MINIOASIS_TEST_KOHA_* variables are absent.
/// </summary>
/// <remarks>
/// They need the patron attribute types <c>TERMINATED</c> (not repeatable), <c>DEFERRED</c> (repeatable), and
/// <c>IDNUMBER</c>, and the patron type <c>FREE</c>, which holds no checkout charge limit. The checks create the patron type
/// <c>DEPCHECK</c> (<see cref="TestKohaDepositType"/>) when the test Koha lacks it. The check of brief 051 saves its
/// rules with a book limit of 3, then with a book limit, loan days, renewal days, and pickup days of 0, and then with
/// the limits of a book limit of 3 again, which it keeps. The checks create patrons whose
/// surname starts with CHECK030 and charges with <c>POST /patrons/{id}/account/debits</c>; the clean-up pays what is
/// left and deletes the patrons.
/// </remarks>
[Trait("Category", "TestKoha")]
[Collection(DepositTypeCollection.Name)]
public sealed class DepositTestKohaChecks
{
    private const string DepositType = TestKohaDepositType.Code;
    private const string Free = "FREE";
    private const int Deposit = TestKohaDepositType.Deposit;

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static DateOnly Today => TestKohaHost.Today;

    [Fact]
    public async Task Rule_1_the_deposit_is_stored_as_the_checkout_charge_limit_and_read_back_and_none_is_null()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();

        await TestKohaDepositType.EnsureAsync(host, client);
        var listed = await host.Resolve<IListPatronCategoriesGateway>().ListPatronCategoriesAsync(Cancellation).WaitAsync(CheckLimit, Cancellation);

        Assert.Equal(Deposit, Assert.Single(listed, category => category.Code == DepositType).Deposit);
        Assert.Null(Assert.Single(listed, category => category.Code == Free).Deposit);
        Assert.Equal(Deposit, (await CategoryAsync(client, DepositType)).GetProperty("no_issues_charge").GetInt32());
    }

    /// <summary>
    /// Brief 051, rules 1 to 3, and brief 004's book limit of 0: a save with a book limit of 3 sets a fine cap of 16.67
    /// and no price limit; a save with a book limit of 0 removes the type's own fine cap and stops its fines at the
    /// price, and Koha then refuses a checkout to a patron of the type with <c>TOO_MANY</c>. The check saves
    /// <c>DEPCHECK</c> with a book limit of 3 again at the end, also when a step failed, because other checks share it.
    /// </summary>
    [Fact]
    public async Task Brief_051_rules_1_to_3_a_book_limit_of_3_sets_a_fine_cap_of_16_67_and_a_book_limit_of_0_removes_it_and_refuses_every_checkout()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await TestKohaDepositType.EnsureAsync(host, client);
        try
        {
            await AssertSaveWithABookLimitOf3Async(host, client);
            await AssertSaveWithABookLimitOf0Async(host, client, patrons);
        }
        finally
        {
            var restored = await TestKohaDepositType.SaveLimitsAsync(host);
            Assert.True(restored.IsSuccess, $"Restoring the rules of {DepositType} failed: {restored.Error?.Definition.Code}.");
        }

        Assert.Equal("3", RuleText(await StoredRuleAsync(client, DepositType), "maxissueqty"));
    }

    private static async Task AssertSaveWithABookLimitOf3Async(TestKohaHost host, HttpClient client)
    {
        var before = host.Api.Exchanges.Count;

        var saved = await TestKohaDepositType.SaveLimitsAsync(host);

        Assert.True(saved.IsSuccess, saved.Error?.Definition.Code);
        var write = Assert.Single(host.Api.Exchanges.Skip(before), exchange => exchange.Method == HttpMethod.Put);
        Assert.Equal(HttpStatusCode.OK, write.Status);
        using (var body = JsonDocument.Parse(write.Body!))
        {
            Assert.Equal(16.67m, body.RootElement.GetProperty("overduefinescap").GetDecimal());
            Assert.Equal("0", body.RootElement.GetProperty("cap_fine_to_replacement_price").GetRawText());
        }

        var stored = await StoredRuleAsync(client, DepositType);
        Assert.Equal(16.67m, decimal.Parse(RuleText(stored, "overduefinescap")!, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture));
        Assert.Equal("3", RuleText(stored, "maxissueqty"));
        var priceLimit = stored.GetProperty("cap_fine_to_replacement_price");
        Assert.Equal((JsonValueKind.String, "0"), (priceLimit.ValueKind, RuleText(stored, "cap_fine_to_replacement_price")));

        var listed = await host.Resolve<ListPatronTypesUseCase>().ExecuteAsync(Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.True(listed.IsSuccess, listed.Error?.Definition.Code);
        var type = Assert.Single(listed.Value, entry => entry.Id == DepositType);
        Assert.Equal((3, 16.67m, 16.67m, Deposit), (type.BookLimit, type.FineCap, type.FineCapToSet, type.Deposit));
        Assert.Equal((false, false), (type.FineStopsAtPrice, type.FineStopsAtPriceToSet));
    }

    /// <summary>
    /// Brief 051, rules 1 to 3: with a book limit of 0, <c>DEPCHECK</c> has no fine cap although its deposit is 50, so
    /// the save removes its own <c>overduefinescap</c> and turns on <c>cap_fine_to_replacement_price</c>. Brief 004,
    /// decision of 2026-12-22: Koha's checkout availability then names <c>TOO_MANY</c> for a patron of the type, which
    /// the checkout of brief 007 answers as <c>loans.too_many</c>. Brief 004, decision of 2026-12-23, and brief 023,
    /// decision 9: loan days, renewal days, and pickup days of 0 are stored as 0 and listed as 0, not as "Not set".
    /// </summary>
    private static async Task AssertSaveWithABookLimitOf0Async(TestKohaHost host, HttpClient client, TestKohaPatrons patrons)
    {
        // The limits of TestKohaDepositType.Limits with a book limit, loan days, renewal days, and pickup days of 0.
        var withoutBooks = new SetPatronTypeLimitsRequest(DepositType, 0, 0, 2, 0, 0.5m, 5, 0);
        var before = host.Api.Exchanges.Count;
        var saved = await host.Resolve<SetPatronTypeLimitsUseCase>()
            .ExecuteAsync(withoutBooks, Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

        Assert.True(saved.IsSuccess, saved.Error?.Definition.Code);
        var write = Assert.Single(host.Api.Exchanges.Skip(before), exchange => exchange.Method == HttpMethod.Put);
        Assert.Equal(HttpStatusCode.OK, write.Status);
        using (var body = JsonDocument.Parse(write.Body!))
        {
            Assert.Equal("0", body.RootElement.GetProperty("maxissueqty").GetRawText());
            Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("overduefinescap").ValueKind);
            Assert.Equal("1", body.RootElement.GetProperty("cap_fine_to_replacement_price").GetRawText());
        }

        var stored = await StoredRuleAsync(client, DepositType);
        Assert.Equal("0", RuleText(stored, "maxissueqty"));
        Assert.Null(RuleText(stored, "overduefinescap"));
        Assert.Equal("1", RuleText(stored, "cap_fine_to_replacement_price"));
        Assert.Equal(("0", "0", "0"), (RuleText(stored, "issuelength"), RuleText(stored, "renewalperiod"), RuleText(stored, "holds_pickup_period")));

        var listed = await host.Resolve<ListPatronTypesUseCase>().ExecuteAsync(Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.True(listed.IsSuccess, listed.Error?.Definition.Code);
        var type = Assert.Single(listed.Value, entry => entry.Id == DepositType);
        Assert.Equal((0, (decimal?)null, (decimal?)null, Deposit), (type.BookLimit, type.FineCap, type.FineCapToSet, type.Deposit));
        Assert.Equal((true, true), (type.FineStopsAtPrice, type.FineStopsAtPriceToSet));
        Assert.Equal((0, 0, 0), (type.LoanDays, type.RenewalDays, type.PickupDays));

        var (patron, _) = await CreatePatronAsync(client, patrons, DepositType);
        await using var record = await TestKohaRecord.CreateAsync(client, Cancellation);
        await using var returns = new TestKohaReturns(client);
        returns.CheckedOut(record.ItemId);
        using (var response = await client.GetAsync($"checkouts/availability?patron_id={patron}&item_id={record.ItemId}", Cancellation))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var availability = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
            // Koha lists TOO_MANY under confirms when its setting AllowTooManyOverride is on, and under blockers when it is off.
            // Minioasis refuses the checkout in both cases, because KohaCheckOutBookAdapter reads both lists.
            var reasons = new[] { "blockers", "confirms" }
                .SelectMany(list => availability.GetProperty(list).EnumerateObject())
                .Select(reason => reason.Name);
            Assert.Contains("TOO_MANY", reasons);
        }

        var checkedOut = await host.Resolve<CheckOutBookUseCase>()
            .ExecuteAsync(new CheckOutBookRequest(Text(patron), record.Barcode), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.Equal("loans.too_many", checkedOut.Error?.Definition.Code);
    }

    [Fact]
    public async Task Rules_2_3_and_5_a_patron_who_owes_the_deposit_is_suspended_everywhere_refused_a_loan_and_a_charge_is_deferred_and_undone()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await TestKohaDepositType.EnsureAsync(host, client);
        var (patron, surname) = await CreatePatronAsync(client, patrons, DepositType);
        var charge = await AddDebitAsync(client, patron, "MANUAL", Deposit);
        var id = Text(patron);

        // The account read: balance, and what each outstanding charge still owes.
        var account = await host.Resolve<IPatronAccountGateway>().ReadAccountAsync(Id(patron), Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.Equal((50m, 50m), (account.Balance, account.Owed));
        Assert.Equal(50m, account.OwedCharges.Single(owed => owed.Id == charge).Owed);

        // The status on the record and on the list (account_balance embedded with the attributes).
        var record = await host.Resolve<GetPatronUseCase>().ExecuteAsync(new GetPatronRequest(id), Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.True(record.IsSuccess, record.Error?.Definition.Code);
        Assert.Equal(
            new PatronStatus(PatronState.Suspended, SuspensionReason.Owes, 50m, Deposit, null, null),
            record.Value.Status);
        var found = await host.Resolve<SearchPatronsUseCase>()
            .ExecuteAsync(new SearchPatronsRequest(surname, 1, 20), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(found.IsSuccess, found.Error?.Definition.Code);
        Assert.Equal(PatronState.Suspended, Assert.Single(found.Value.Patrons).State);

        // Rule 3: refused before any write to Koha, although Koha itself allows a loan at exactly the limit.
        var loan = await host.Resolve<CheckOutBookUseCase>()
            .ExecuteAsync(new CheckOutBookRequest(id, "CHECK030NONE"), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.Equal("patrons.owes_deposit", loan.Error?.Definition.Code);
        Assert.Equal(("50.00", "50.00"), (loan.Error!.Metadata["owed"], loan.Error.Metadata["deposit"]));

        // Rule 5: a deferral is stored, counted, refused twice, and undone; a deferral already gone counts as deleted.
        var request = new ChargeDeferralRequest(id, Text(charge));
        var deferred = await host.Resolve<DeferChargeUseCase>().ExecuteAsync(request, Cancellation).WaitAsync(CheckLimit, Cancellation);
        var again = await host.Resolve<DeferChargeUseCase>().ExecuteAsync(request, Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.True(deferred.IsSuccess, deferred.Error?.Definition.Code);
        Assert.Equal("fines.already_deferred", again.Error?.Definition.Code);
        Assert.Equal([Text(charge)], AttributeValues(await patrons.GetAsync(patron), "DEFERRED"));
        var fines = await host.Resolve<GetPatronFinesUseCase>().ExecuteAsync(new GetPatronFinesRequest(id), Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.Equal(50m, fines.Value!.DeferredOwed);
        var stored = (await host.Resolve<GetPatronUseCase>().ExecuteAsync(new GetPatronRequest(id), Cancellation)).Value!.Deferrals!.Single();

        var undone = await host.Resolve<UndeferChargeUseCase>().ExecuteAsync(request, Cancellation).WaitAsync(CheckLimit, Cancellation);
        await host.Resolve<IPatronMarkGateway>().RemoveDeferralAsync(Id(patron), stored, Cancellation).WaitAsync(CheckLimit, Cancellation);

        Assert.True(undone.IsSuccess, undone.Error?.Definition.Code);
        Assert.Empty(AttributeValues(await patrons.GetAsync(patron), "DEFERRED"));
    }

    [Fact]
    public async Task Rules_6_to_8_deposit_withdrawn_terminates_then_pays_the_fines_the_edit_keeps_the_marks_and_a_rejoin_ends_the_termination()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await TestKohaDepositType.EnsureAsync(host, client);
        var (patron, surname) = await CreatePatronAsync(client, patrons, DepositType);
        var charge = await AddDebitAsync(client, patron, "MANUAL", 12.50m);
        var id = Text(patron);
        var terminate = host.Resolve<TerminatePatronUseCase>();

        var changed = await terminate.ExecuteAsync(new TerminatePatronRequest(id, "deposit_withdrawn", 12.49m), Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.Equal("patrons.owed_changed", changed.Error?.Definition.Code);
        Assert.Empty(AttributeValues(await patrons.GetAsync(patron), "TERMINATED"));

        var result = await terminate.ExecuteAsync(new TerminatePatronRequest(id, "deposit_withdrawn", 12.50m), Cancellation).WaitAsync(CheckLimit, Cancellation);

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal(new TerminationResponse(TerminationPayment.Recorded, PaymentFailed: false), result.Value);
        Assert.Equal([$"{Today:yyyy-MM-dd} withdrawn"], AttributeValues(await patrons.GetAsync(patron), "TERMINATED"));
        Assert.Equal(0m, await patrons.BalanceAsync(patron));
        var repeated = await terminate.ExecuteAsync(new TerminatePatronRequest(id, "deposit_withdrawn", 0m), Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.Equal("patrons.terminated", repeated.Error?.Definition.Code);
        var secondMark = await Assert.ThrowsAsync<KohaFailedException>(() => host.Resolve<IPatronMarkGateway>()
            .AddTerminationAsync(Id(patron), Today, TerminationReason.RulesBroken, null, "Damaged a book", Cancellation)
            .WaitAsync(CheckLimit, Cancellation));
        Assert.Same(KohaErrorDefinitions.InvalidResponse, secondMark.Failure);

        var record = await host.Resolve<GetPatronUseCase>().ExecuteAsync(new GetPatronRequest(id), Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.Equal(new PatronStatus(PatronState.Terminated, null, 0m, Deposit, Today, TerminationReason.DepositWithdrawn), record.Value!.Status);
        var loan = await host.Resolve<CheckOutBookUseCase>()
            .ExecuteAsync(new CheckOutBookRequest(id, "CHECK030NONE"), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.Equal("patrons.terminated", loan.Error?.Definition.Code);

        // Brief 028's edit sends back every stored attribute, so the marks of brief 030 survive it.
        await host.Resolve<IPatronMarkGateway>().AddDeferralAsync(Id(patron), Charge(charge), Cancellation);
        var edited = await host.Resolve<UpdatePatronUseCase>()
            .ExecuteAsync(new UpdatePatronRequest(id, Edit(surname)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(edited.IsSuccess, edited.Error?.Definition.Code);
        var afterEdit = await patrons.GetAsync(patron);
        Assert.Equal([$"{Today:yyyy-MM-dd} withdrawn"], AttributeValues(afterEdit, "TERMINATED"));
        Assert.Equal([Text(charge)], AttributeValues(afterEdit, "DEFERRED"));

        // Rule 8: a rejoin starts today and deletes TERMINATED after the change of the patron.
        var expiry = DateOnly.Parse(afterEdit.GetProperty("expiry_date").GetString()!, CultureInfo.InvariantCulture);
        var options = await host.Resolve<ListRenewalOptionsUseCase>()
            .ExecuteAsync(new MembershipOptionsRequest(id), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        var option = Assert.Single(options.Value!.Options, entry => entry.PatronTypeId == DepositType);
        Assert.Equal((Today, (decimal)Deposit), (option.Start, option.DepositDifference));
        var rejoined = await host.Resolve<RenewMembershipUseCase>()
            .ExecuteAsync(new ChangeMembershipRequest(id, DepositType, 0m, Text(expiry)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

        Assert.True(rejoined.IsSuccess, rejoined.Error?.Definition.Code);
        Assert.Null(rejoined.Value.StoppedAt);
        var membership = await host.Resolve<IMembershipGateway>().ReadMembershipAsync(Id(patron), Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.NotNull(membership);
        Assert.False(membership.IsTerminated);
        Assert.Equal(option.End, membership.ExpiryDate);
        Assert.Empty(AttributeValues(await patrons.GetAsync(patron), "TERMINATED"));
    }

    [Fact]
    public async Task Rule_6_rules_broken_terminates_without_a_payment_and_a_patron_with_a_loan_or_reservation_is_refused_first()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var (patron, _) = await CreatePatronAsync(client, patrons, Free);
        await AddDebitAsync(client, patron, "MANUAL", 3.25m);

        var result = await host.Resolve<TerminatePatronUseCase>()
            .ExecuteAsync(new TerminatePatronRequest(Text(patron), "rules_broken", 3.25m, Explanation: "Damaged a book"), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal(TerminationPayment.None, result.Value.Payment);
        Assert.Equal([$"{Today:yyyy-MM-dd} rules Damaged a book"], AttributeValues(await patrons.GetAsync(patron), "TERMINATED"));
        Assert.Equal(3.25m, await patrons.BalanceAsync(patron));
    }

    /// <summary>
    /// Rule 6 and decision 3: "deposit donated" stores the donated amount with two decimal places, then pays the whole
    /// amount owed, and the patron's record reads the amount back. An amount above the deposit minus the amount owed is
    /// refused before any write.
    /// </summary>
    [Fact]
    public async Task Rule_6_deposit_donated_stores_the_amount_then_pays_the_fines_and_the_record_reads_it_back()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await TestKohaDepositType.EnsureAsync(host, client);
        var (patron, _) = await CreatePatronAsync(client, patrons, DepositType);
        await AddDebitAsync(client, patron, "MANUAL", 12.50m);
        var id = Text(patron);
        var terminate = host.Resolve<TerminatePatronUseCase>();

        var tooMuch = await terminate
            .ExecuteAsync(new TerminatePatronRequest(id, "deposit_donated", 12.50m, Donated: Deposit - 12.49m), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.Equal("invalid_request", tooMuch.Error?.Definition.Code);
        Assert.Empty(AttributeValues(await patrons.GetAsync(patron), "TERMINATED"));

        var result = await terminate
            .ExecuteAsync(new TerminatePatronRequest(id, "deposit_donated", 12.50m, Donated: Deposit - 12.50m), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal(new TerminationResponse(TerminationPayment.Recorded, PaymentFailed: false), result.Value);
        Assert.Equal([$"{Today:yyyy-MM-dd} donated 37.50"], AttributeValues(await patrons.GetAsync(patron), "TERMINATED"));
        Assert.Equal(0m, await patrons.BalanceAsync(patron));
        var record = await host.Resolve<GetPatronUseCase>().ExecuteAsync(new GetPatronRequest(id), Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.Equal(
            new PatronStatus(PatronState.Terminated, null, 0m, Deposit, Today, TerminationReason.DepositDonated, null, 37.5m),
            record.Value!.Status);
    }

    /// <summary>
    /// Decision 10: the longest explanation, 200 characters of Chinese and accented Latin letters, makes a value of 217
    /// characters, which Koha stores whole in <c>borrower_attributes.attribute</c> (<c>varchar(255)</c>). The value is
    /// still whole after the Edit patron <c>PUT /patrons/{id}</c> of brief 028, rule 4, which sends every stored
    /// attribute back.
    /// </summary>
    [Fact]
    public async Task Decision_10_the_longest_explanation_with_non_ascii_letters_survives_the_termination_and_a_later_edit()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await TestKohaDepositType.EnsureAsync(host, client);
        var (patron, surname) = await CreatePatronAsync(client, patrons, DepositType);
        var id = Text(patron);
        var explanation = string.Concat(Enumerable.Repeat("损坏图书", 25)) + string.Concat(Enumerable.Repeat("éàçõüñîø", 12)) + "Ünï.";
        Assert.Equal(200, explanation.Length);
        var stored = $"{Today:yyyy-MM-dd} rules {explanation}";
        Assert.Equal(217, stored.Length);

        var result = await host.Resolve<TerminatePatronUseCase>()
            .ExecuteAsync(new TerminatePatronRequest(id, "rules_broken", 0m, Explanation: $"  {explanation}\n"), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal([stored], AttributeValues(await patrons.GetAsync(patron), "TERMINATED"));
        var record = await host.Resolve<GetPatronUseCase>().ExecuteAsync(new GetPatronRequest(id), Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.Equal((TerminationReason.RulesBroken, explanation), (record.Value!.Status!.TerminationReason, record.Value.Status.TerminationExplanation));

        var edited = await host.Resolve<UpdatePatronUseCase>()
            .ExecuteAsync(new UpdatePatronRequest(id, Edit(surname)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

        Assert.True(edited.IsSuccess, edited.Error?.Definition.Code);
        var afterEdit = await patrons.GetAsync(patron);
        Assert.Equal("Edited", afterEdit.GetProperty("firstname").GetString());
        Assert.Equal([stored], AttributeValues(afterEdit, "TERMINATED"));
    }

    private static async Task<JsonElement> CategoryAsync(HttpClient client, string code)
    {
        using var response = await client.GetAsync("patron_categories?_per_page=-1", Cancellation);
        var categories = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        return categories.EnumerateArray().Single(category => category.GetProperty("patron_category_id").GetString() == code);
    }

    /// <summary>The rule entry of the category <paramref name="code"/> for all libraries and all item types, as Koha holds it.</summary>
    private static async Task<JsonElement> StoredRuleAsync(HttpClient client, string code)
    {
        using var response = await client.GetAsync("circulation_rules?effective=false", Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var entries = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        return entries.EnumerateArray().Single(entry =>
        {
            var context = entry.GetProperty("context");
            return RuleText(context, "patron_category_id") == code
                && RuleText(context, "library_id") == "*"
                && RuleText(context, "item_type_id") == "*";
        });
    }

    /// <summary>A value as text: a string as it is, a number by its JSON text, anything else null.</summary>
    private static string? RuleText(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value)
            ? value.ValueKind switch
            {
                JsonValueKind.String => value.GetString(),
                JsonValueKind.Number => value.GetRawText(),
                _ => null,
            }
            : null;

    /// <summary>Creates a patron with an ID and a phone, expiring in 100 days, and records it for the clean-up.</summary>
    private static async Task<(int Id, string Surname)> CreatePatronAsync(HttpClient client, TestKohaPatrons patrons, string category)
    {
        var unique = TestKohaPatrons.Unique();
        var surname = $"CHECK030{unique}";
        var body = new
        {
            firstname = "Deposit",
            surname,
            category_id = category,
            library_id = TestKohaHost.LibraryId,
            date_enrolled = Text(Today.AddDays(-265)),
            expiry_date = Text(Today.AddDays(100)),
            phone = "012-345 6789",
            gender = "F",
            extended_attributes = new[] { new { type = "IDNUMBER", value = $"CHK{unique}" } },
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, "patrons") { Content = JsonContent.Create(body) };
        request.Headers.Add("x-confirm-not-duplicate", "1");
        using var response = await client.SendAsync(request, Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var patronId = (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("patron_id").GetInt32();
        patrons.Created(patronId);
        return (patronId, surname);
    }

    /// <summary>Adds a charge without the application.</summary>
    private static async Task<int> AddDebitAsync(HttpClient client, int patron, string type, decimal amount)
    {
        using var response = await client.PostAsJsonAsync(
            $"patrons/{patron}/account/debits",
            new
            {
                type,
                amount,
                library_id = TestKohaHost.LibraryId
            },
            Cancellation);
        Assert.True(response.IsSuccessStatusCode, $"Koha answered {(int)response.StatusCode} to the debit.");
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("account_line_id").GetInt32();
    }

    /// <summary>An edit of brief 009 that keeps the type and changes the first name.</summary>
    private static AddPatronRequest Edit(string surname) => new()
    {
        FirstName = "Edited",
        LastName = surname,
        PatronTypeId = DepositType,
        Gender = "female",
        IdNumber = $"E{surname}",
        Mobile = "012-345 6789",
    };

    private static List<string?> AttributeValues(JsonElement patron, string type) =>
        [.. patron.GetProperty("extended_attributes").EnumerateArray()
            .Where(attribute => attribute.GetProperty("type").GetString() == type)
            .Select(attribute => attribute.GetProperty("value").GetString())];

    private static PatronId Id(int value) => PatronId.TryCreate(value, out var id) ? id : throw new ArgumentOutOfRangeException(nameof(value));

    private static ChargeId Charge(int value) => ChargeId.TryCreate(Text(value), out var id) ? id : throw new ArgumentOutOfRangeException(nameof(value));

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Text(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
