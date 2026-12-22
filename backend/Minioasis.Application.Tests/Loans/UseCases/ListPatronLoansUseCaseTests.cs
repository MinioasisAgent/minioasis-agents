using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Fines.TestDoubles;
using Minioasis.Application.Tests.Loans.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Minioasis.Application.Tests.Shared.TestDoubles;
using System.Globalization;
using Xunit;

namespace Minioasis.Application.Tests.Loans.UseCases;

public sealed class ListPatronLoansUseCaseTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-09T04:00:00Z", CultureInfo.InvariantCulture);

    [Fact]
    public async Task Rule_007_9_orders_the_loans_by_exact_checkout_date_time_latest_first_then_by_item_number()
    {
        // 40 was checked out last and is due first, and 7 was checked out after the books of 1 December and is due after them, so
        // the due date in either direction gives another order. 12 and 11 were checked out on the same day, 12 later, so the
        // time of day counts and not only the calendar date. 31 and 30 were checked out in the same second and are given in
        // the wrong order, so the item number decides between them.
        var gateway = new FakeListPatronLoansGateway(
        [
            LoanRecords.Loan(11, "2026-12-01T10:00:00+08:00", "2026-12-23T23:59:00+08:00"),
            LoanRecords.Loan(31, "2026-12-01T08:30:00+08:00", "2026-12-23T23:59:00+08:00"),
            LoanRecords.Loan(7, "2026-12-05T09:00:00+08:00", "2027-01-05T23:59:00+08:00"),
            LoanRecords.Loan(40, "2026-12-09T09:00:00+08:00", "2026-12-16T23:59:00+08:00"),
            LoanRecords.Loan(30, "2026-12-01T08:30:00+08:00", "2026-12-23T23:59:00+08:00"),
            LoanRecords.Loan(12, "2026-12-01T18:00:00+08:00", "2026-12-23T23:59:00+08:00"),
        ]);

        var result = await ExecuteAsync(gateway, "42");

        Assert.True(result.IsSuccess);
        Assert.Equal(["40", "7", "12", "11", "30", "31"], result.Value.Loans.Select(loan => loan.ItemId));
        Assert.Equal(42, gateway.LastPatronId!.Value);
    }

    [Fact]
    public async Task Rule_007_7_gives_the_calendar_dates_of_kohas_date_times_without_converting_them()
    {
        var gateway = new FakeListPatronLoansGateway(
        [
            LoanRecords.Loan(232, "2026-12-09T00:21:46+08:00", "2026-12-23T23:59:00+08:00", barcode: null, title: null),
        ]);

        var result = await ExecuteAsync(gateway, "42");

        Assert.Equal(
            new LoanResponse("232", "1232", null, null, DateTimeOffset.Parse("2026-12-09T00:21:46+08:00", CultureInfo.InvariantCulture), new DateOnly(2026, 12, 23), Overdue: false, Renewals: 0, Lost: false, LostCharge: null),
            Assert.Single(result.Value!.Loans));
    }

    [Theory]
    [InlineData("2026-12-09T11:59:59+08:00", true)]
    [InlineData("2026-12-09T12:00:00+08:00", false)]
    [InlineData("2026-12-09T23:59:00+08:00", false)]
    [InlineData("2026-12-08T23:59:00+08:00", true)]
    public async Task Rule_007_8_a_loan_is_overdue_when_its_due_date_time_is_earlier_than_now(string dueAt, bool overdue)
    {
        var gateway = new FakeListPatronLoansGateway(
        [
            LoanRecords.Loan(232, "2026-12-01T10:00:00+08:00", dueAt),
        ]);

        var result = await ExecuteAsync(gateway, "42");

        Assert.Equal(overdue, Assert.Single(result.Value!.Loans).Overdue);
    }

    [Fact]
    public async Task Returns_an_empty_list_for_a_patron_without_loans()
    {
        var result = await ExecuteAsync(new FakeListPatronLoansGateway([]), "42");

        Assert.Empty(result.Value!.Loans);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("01")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("2147483648")]
    public async Task Refuses_an_invalid_patron_id_without_calling_koha(string id)
    {
        var gateway = new FakeListPatronLoansGateway([]);
        var patrons = new FakeGetPatronGateway(LoanRecords.Patron());

        var result = await ExecuteAsync(gateway, id, patrons);

        Assert.Same(PatronErrorDefinitions.InvalidIdentifier, result.Error!.Definition);
        Assert.Equal(0, gateway.Calls);
        Assert.Equal(0, patrons.Calls);
    }

    [Fact]
    public async Task Reports_a_patron_that_koha_removed_before_the_read_of_the_loans_as_not_found_with_its_number()
    {
        var result = await ExecuteAsync(
            new FakeListPatronLoansGateway(null),
            "77");

        Assert.Same(PatronErrorDefinitions.NotFound, result.Error!.Definition);
        Assert.Equal("77", result.Error.Metadata["id"]);
    }

    [Fact]
    public async Task Rule_021_9_each_loan_carries_kohas_renewal_count()
    {
        var gateway = new FakeListPatronLoansGateway(
        [
            LoanRecords.Loan(232, "2026-12-01T10:00:00+08:00", "2026-12-23T23:59:00+08:00", renewals: 2),
        ]);

        var result = await ExecuteAsync(gateway, "42");

        Assert.Equal(2, Assert.Single(result.Value!.Loans).Renewals);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(0)]
    [InlineData(null)]
    public async Task Rule_021_10_gives_the_renewals_of_the_patrons_type_as_the_gateway_read_them(int? renewalsAllowed)
    {
        var patrons = new FakeGetPatronGateway(LoanRecords.Patron(patronTypeId: "M3"));
        var renewals = new FakeGetRenewalsAllowedGateway(renewalsAllowed);

        var result = await ExecuteAsync(Listed(), "42", patrons, renewals);

        Assert.True(result.IsSuccess);
        Assert.Equal(renewalsAllowed, result.Value.RenewalsAllowed);
        Assert.Equal("M3", renewals.LastPatronTypeCode);
        Assert.Equal(42, patrons.LastPatronId!.Value);
    }

    [Fact]
    public async Task Rule_021_10_a_patron_without_a_type_has_no_renewal_number_and_no_rule_is_read()
    {
        var patrons = new FakeGetPatronGateway(LoanRecords.Patron(patronTypeId: null));
        var renewals = new FakeGetRenewalsAllowedGateway(2);

        var result = await ExecuteAsync(Listed(), "42", patrons, renewals);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.RenewalsAllowed);
        Assert.Equal(0, renewals.Calls);
    }

    [Fact]
    public async Task Rule_021_10_reads_the_patron_first_and_a_patron_that_koha_does_not_have_reads_nothing_else()
    {
        var patrons = new FakeGetPatronGateway((GetPatronResponse?)null);
        var renewals = new FakeGetRenewalsAllowedGateway(2);
        var loans = Listed();

        var result = await ExecuteAsync(loans, "77", patrons, renewals);

        Assert.Same(PatronErrorDefinitions.NotFound, result.Error!.Definition);
        Assert.Equal("77", result.Error.Metadata["id"]);
        Assert.Equal(0, renewals.Calls);
        Assert.Equal(0, loans.Calls);
    }

    /// <remarks>The loan of item 232 has the number 5232.</remarks>
    [Theory]
    [InlineData("4.99", true)]
    [InlineData("5.00", true)]
    [InlineData("5.01", false)]
    public async Task Rule_051_4_without_a_fine_cap_a_late_copy_counts_as_lost_when_its_unreturned_fine_reaches_its_price(string price, bool lost)
    {
        var accounts = new FakePatronAccountGateway { UnreturnedFines = Fines(FakePatronAccountGateway.GrowingFineOf(5m, 5m, id: 153, checkoutId: 5232)) };
        var gateway = new FakeListPatronLoansGateway(
        [
            LoanRecords.Loan(232, "2026-11-15T10:00:00+08:00", "2026-11-29T23:59:00+08:00", price: decimal.Parse(price, CultureInfo.InvariantCulture)),
        ]);

        var result = await ExecuteAsync(gateway, "42", accounts: accounts);

        var loan = Assert.Single(result.Value!.Loans);
        Assert.Equal((true, lost), (loan.Overdue, loan.Lost));
        Assert.Equal(42, Assert.Single(accounts.UnreturnedFinesPatrons).Value);
    }

    [Fact]
    public async Task Rule_051_4_the_amount_charged_counts_not_the_amount_still_owed_and_only_the_fine_of_that_loan_counts()
    {
        var accounts = new FakePatronAccountGateway
        {
            UnreturnedFines = Fines(
                FakePatronAccountGateway.GrowingFineOf(5m, 1m, id: 153, checkoutId: 5232),
                FakePatronAccountGateway.GrowingFineOf(9m, 9m, id: 154, checkoutId: 9999)),
        };
        var gateway = new FakeListPatronLoansGateway(
        [
            LoanRecords.Loan(232, "2026-11-15T10:00:00+08:00", "2026-11-29T23:59:00+08:00", price: 5m),
            LoanRecords.Loan(233, "2026-11-15T10:00:00+08:00", "2026-11-29T23:59:00+08:00", price: 5m),
        ]);

        var result = await ExecuteAsync(gateway, "42", accounts: accounts);

        Assert.Equal([("232", true), ("233", false)], result.Value!.Loans.OrderBy(loan => loan.ItemId).Select(loan => (loan.ItemId, loan.Lost)));
        Assert.Single(accounts.UnreturnedFinesPatrons);
    }

    /// <summary>Without a fine cap, an overdue loan without a price above 0 has no limit, and no fines are read.</summary>
    [Fact]
    public async Task Rule_051_4_without_a_fine_cap_only_an_overdue_loan_with_a_price_can_count_and_no_fines_are_read()
    {
        var accounts = new FakePatronAccountGateway { UnreturnedFines = Fines(FakePatronAccountGateway.GrowingFineOf(9m, 9m, id: 153, checkoutId: 5003)) };
        var gateway = new FakeListPatronLoansGateway(
        [
            LoanRecords.Loan(1, "2026-11-15T10:00:00+08:00", "2026-11-29T23:59:00+08:00", price: null),
            LoanRecords.Loan(2, "2026-11-15T10:00:00+08:00", "2026-11-29T23:59:00+08:00", price: 0m),
            LoanRecords.Loan(3, "2026-12-08T10:00:00+08:00", "2026-12-22T23:59:00+08:00", price: 0.01m),
        ]);

        var result = await ExecuteAsync(gateway, "42", accounts: accounts);

        Assert.All(result.Value!.Loans, loan => Assert.False(loan.Lost));
        Assert.Empty(accounts.Calls);
    }

    /// <summary>
    /// The limit is the fine cap of the patron's type when there is one, whatever the copy costs, and otherwise the copy's
    /// price when it is above 0. The loan of item 232 has the number 5232; the patron's type is M3.
    /// </summary>
    [Theory]
    [InlineData("20", "16.67", "16.67", true)]
    [InlineData("20", "16.67", "16.66", false)]
    [InlineData("20", "16.67", "17", true)]
    [InlineData("10", "16.67", "10", false)]
    [InlineData("10", "16.67", "16.66", false)]
    [InlineData("10", "16.67", "16.67", true)]
    [InlineData(null, "5", "5", true)]
    [InlineData(null, "5", "4.99", false)]
    [InlineData("0", "5", "5", true)]
    [InlineData("0", "5", "4.99", false)]
    [InlineData("5", null, "5", true)]
    [InlineData("5", null, "4.99", false)]
    public async Task Rule_051_4_a_late_copy_counts_as_lost_when_its_unreturned_fine_reaches_the_cap_or_without_a_cap_its_price(
        string? price,
        string? fineCap,
        string fine,
        bool lost)
    {
        var accounts = new FakePatronAccountGateway
        {
            UnreturnedFines = Fines(FakePatronAccountGateway.GrowingFineOf(Amount(fine)!.Value, 0m, id: 153, checkoutId: 5232)),
        };
        var rules = RulesWithCap("M3", Amount(fineCap));
        var gateway = new FakeListPatronLoansGateway(
            [LoanRecords.Loan(232, "2026-11-15T10:00:00+08:00", "2026-11-29T23:59:00+08:00", price: Amount(price))]);

        var result = await ExecuteAsync(gateway, "42", accounts: accounts, rules: rules);

        var loan = Assert.Single(result.Value!.Loans);
        Assert.Equal((true, lost), (loan.Overdue, loan.Lost));
        Assert.Equal(["rules"], rules.Calls);
    }

    [Fact]
    public async Task Rule_051_4_only_the_cap_of_the_patrons_own_type_counts()
    {
        var accounts = new FakePatronAccountGateway { UnreturnedFines = Fines(FakePatronAccountGateway.GrowingFineOf(5m, 5m, id: 153, checkoutId: 5232)) };
        var rules = new FakePatronTypeKoha
        {
            Rules =
            [
                new PatronTypeRuleEntry("m3", new StoredPatronTypeLimits(3, 21, 2, 14, 0.5m, 5, 3, FineCap: 1m)),
                new PatronTypeRuleEntry("M5", new StoredPatronTypeLimits(5, 21, 2, 14, 0.5m, 5, 3, FineCap: 1m)),
            ],
        };
        var gateway = new FakeListPatronLoansGateway(
            [LoanRecords.Loan(232, "2026-11-15T10:00:00+08:00", "2026-11-29T23:59:00+08:00", price: null)]);

        var result = await ExecuteAsync(gateway, "42", accounts: accounts, rules: rules);

        Assert.False(Assert.Single(result.Value!.Loans).Lost);
        Assert.Empty(accounts.Calls);
    }

    [Fact]
    public async Task Rule_051_4_the_rules_are_read_once_and_only_when_a_loan_is_overdue()
    {
        var rules = RulesWithCap("M3", 5m);
        var accounts = new FakePatronAccountGateway();
        var current = new FakeListPatronLoansGateway(
            [LoanRecords.Loan(3, "2026-12-08T10:00:00+08:00", "2026-12-22T23:59:00+08:00", price: null)]);

        var result = await ExecuteAsync(current, "42", accounts: accounts, rules: rules);

        Assert.True(result.IsSuccess);
        Assert.Empty(rules.Calls);
        Assert.Empty(accounts.Calls);

        var late = new FakeListPatronLoansGateway(
        [
            LoanRecords.Loan(1, "2026-11-15T10:00:00+08:00", "2026-11-29T23:59:00+08:00", price: null),
            LoanRecords.Loan(2, "2026-11-15T10:00:00+08:00", "2026-11-29T23:59:00+08:00", price: 9m),
        ]);
        result = await ExecuteAsync(late, "42", accounts: accounts, rules: rules);

        Assert.True(result.IsSuccess);
        Assert.Equal(["rules"], rules.Calls);
        Assert.Single(accounts.UnreturnedFinesPatrons);
    }

    [Fact]
    public async Task Rule_051_4_a_patron_without_a_type_has_no_cap_and_no_rule_is_read()
    {
        var rules = RulesWithCap("M3", 5m);
        var accounts = new FakePatronAccountGateway { UnreturnedFines = Fines(FakePatronAccountGateway.GrowingFineOf(5m, 5m, id: 153, checkoutId: 5232)) };
        var gateway = new FakeListPatronLoansGateway(
            [LoanRecords.Loan(232, "2026-11-15T10:00:00+08:00", "2026-11-29T23:59:00+08:00", price: null)]);

        var result = await ExecuteAsync(
            gateway,
            "42",
            new FakeGetPatronGateway(LoanRecords.Patron(patronTypeId: null)),
            accounts: accounts,
            rules: rules);

        Assert.False(Assert.Single(result.Value!.Loans).Lost);
        Assert.Empty(rules.Calls);
    }

    [Fact]
    public async Task Rule_051_4_a_failure_of_the_read_of_the_rules_reaches_the_caller_and_no_fines_are_read()
    {
        var rules = RulesWithCap("M3", 5m);
        rules.RulesFailure = KohaFailure.Unavailable();
        var accounts = new FakePatronAccountGateway();
        var gateway = new FakeListPatronLoansGateway(
            [LoanRecords.Loan(232, "2026-11-15T10:00:00+08:00", "2026-11-29T23:59:00+08:00", price: 5m)]);

        await Assert.ThrowsAsync<KohaFailedException>(() => ExecuteAsync(gateway, "42", accounts: accounts, rules: rules));

        Assert.Empty(accounts.Calls);
    }

    [Fact]
    public async Task Brief_039_each_loan_carries_its_lost_charge_the_price_times_the_multiple_or_null_without_a_price()
    {
        var gateway = new FakeListPatronLoansGateway(
        [
            LoanRecords.Loan(1, "2026-12-03T10:00:00+08:00", "2026-12-23T23:59:00+08:00", price: 45.9m),
            LoanRecords.Loan(2, "2026-12-02T10:00:00+08:00", "2026-12-23T23:59:00+08:00", price: 10.03m),
            LoanRecords.Loan(3, "2026-12-01T10:00:00+08:00", "2026-12-23T23:59:00+08:00", price: null),
        ]);

        var result = await ExecuteAsync(gateway, "42", lostCharge: LostBookCharges.Of("1.5"));

        Assert.Equal([68.85m, 15.05m, null], result.Value!.Loans.Select(loan => loan.LostCharge));
    }

    private static IReadOnlyList<AccountCharge> Fines(params AccountCharge[] fines) =>
        fines;

    private static FakeListPatronLoansGateway Listed() => new([]);

    private static decimal? Amount(string? text) => text is null ? null : decimal.Parse(text, CultureInfo.InvariantCulture);

    /// <summary>The rules of one patron type with the fine cap <paramref name="fineCap"/>.</summary>
    private static FakePatronTypeKoha RulesWithCap(string code, decimal? fineCap) => new()
    {
        Rules = [new PatronTypeRuleEntry(code, new StoredPatronTypeLimits(3, 21, 2, 14, 0.5m, 5, 3, FineCap: fineCap))],
    };

    private static Task<ApplicationResult<PatronLoansResponse>> ExecuteAsync(
        FakeListPatronLoansGateway loans,
        string id,
        FakeGetPatronGateway? patrons = null,
        FakeGetRenewalsAllowedGateway? renewals = null,
        FakePatronAccountGateway? accounts = null,
        LostBookCharge? lostCharge = null,
        FakePatronTypeKoha? rules = null) =>
        new ListPatronLoansUseCase(
                patrons ?? new FakeGetPatronGateway(LoanRecords.Patron()),
                renewals ?? new FakeGetRenewalsAllowedGateway(2),
                loans,
                new LostLoanReader(accounts ?? new FakePatronAccountGateway(), rules ?? new FakePatronTypeKoha()),
                lostCharge ?? LostBookCharges.Of(),
                new FixedTimeProvider(Now))
            .ExecuteAsync(new ListPatronLoansRequest(id), TestContext.Current.CancellationToken);
}
