using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Outcomes;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Fines.Results;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Fines.TestDoubles;
using Minioasis.Application.Tests.Loans.TestDoubles;
using System.Globalization;
using Xunit;

namespace Minioasis.Application.Tests.Fines.UseCases;

public sealed class GetPatronFinesUseCaseTests
{
    /// <summary>11 December 2026, 10:00 in Koha's time zone (+08:00).</summary>
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-11T02:00:00Z", CultureInfo.InvariantCulture);

    [Fact]
    public async Task Rule_2_returns_the_amount_owed_and_the_unapplied_credit_rounded_and_reads_no_rule_without_a_late_loan()
    {
        var account = new FakePatronAccountGateway { Account = FinesGatewayResult<PatronAccount>.Read(FakePatronAccountGateway.AccountOf(5.005m, 0.333m)) };
        var estimates = new FakeFineEstimateGateway();

        var result = await ExecuteAsync(account, estimates, Loan("2026-12-11T23:59:00+08:00"));

        Assert.True(result.IsSuccess);
        Assert.Equal((5.01m, 0.33m), (result.Value.Owed, result.Value.UnappliedCredit));
        Assert.Empty(result.Value.LateBooks);
        Assert.Equal(0m, result.Value.LateBooksEstimate);
        Assert.Equal(0, estimates.Calls);
    }

    [Fact]
    public async Task Rule_7_a_loan_is_late_when_its_due_date_at_kohas_offset_is_before_today()
    {
        // 02:00 UTC is 10:00 on 11 December at +08:00, but still 10 December at -05:00.
        var estimates = new FakeFineEstimateGateway();

        var result = await ExecuteAsync(
            new FakePatronAccountGateway(),
            estimates,
            Loan("2026-12-10T23:59:00+08:00", itemId: 1),
            Loan("2026-12-10T20:00:00-05:00", itemId: 2));

        var book = Assert.Single(result.Value!.LateBooks);
        Assert.Equal("1", book.ItemId);
        Assert.Equal(new DateOnly(2026, 12, 10), book.DueDate);
        Assert.Equal(1, book.DaysLate);
        Assert.Equal("M3", estimates.LastCategoryCode);
    }

    [Fact]
    public async Task Rule_7_subtracts_the_closed_days_from_the_due_date_to_today_both_included_and_orders_the_most_overdue_first()
    {
        var estimates = new FakeFineEstimateGateway
        {
            ClosedDays = new HashSet<DateOnly> { new(2026, 12, 1), new(2026, 12, 6), new(2026, 12, 11) },
        };

        var result = await ExecuteAsync(
            new FakePatronAccountGateway(),
            estimates,
            Loan("2026-12-06T23:59:00+08:00", itemId: 2),
            Loan("2026-12-01T23:59:00+08:00", itemId: 1));

        Assert.Equal((new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 11)), estimates.LastRange);
        Assert.Equal(["1", "2"], result.Value!.LateBooks.Select(book => book.ItemId));
        Assert.Equal([7, 3], result.Value.LateBooks.Select(book => book.DaysLate));
        Assert.Equal([3.5m, 1.5m], result.Value.LateBooks.Select(book => book.EstimatedFine));
        Assert.Equal(5m, result.Value.LateBooksEstimate);
    }

    [Fact]
    public async Task Rule_7_asks_koha_for_at_most_the_last_365_days()
    {
        var estimates = new FakeFineEstimateGateway();

        await ExecuteAsync(new FakePatronAccountGateway(), estimates, Loan("2024-01-01T23:59:00+08:00"));

        Assert.Equal((new DateOnly(2025, 12, 11), new DateOnly(2026, 12, 11)), estimates.LastRange);
    }

    /// <summary>
    /// Rule 7 for 10 days late. Columns: fine, grace days, charge period, charged at the start, cap, whether the grace
    /// period counts, and the estimate.
    /// </summary>
    [Theory]
    [InlineData("0.5", 0, 1, false, "0", true, "5.00")]
    [InlineData("0.5", 10, 1, false, "0", true, "0")]
    [InlineData("0.5", 3, 1, false, "0", true, "5.00")]
    [InlineData("0.5", 3, 1, false, "0", false, "3.50")]
    [InlineData("1", 0, 3, false, "0", true, "3.00")]
    [InlineData("1", 0, 3, true, "0", true, "4.00")]
    [InlineData("0.5", 0, 1, false, "2", true, "2.00")]
    [InlineData("0.5", 0, 0, false, "0", true, "0")]
    [InlineData("0.5", 0, null, false, "0", true, "0")]
    public async Task Rule_7_estimates_the_fine_as_koha_calculates_it(
        string fine,
        int grace,
        int? chargePeriod,
        bool chargeAtStart,
        string cap,
        bool includeGrace,
        string expected)
    {
        var estimates = new FakeFineEstimateGateway
        {
            Rules = FinesGatewayResult<OverdueFineRules>.Read(new OverdueFineRules(
                decimal.Parse(fine, CultureInfo.InvariantCulture),
                grace,
                chargePeriod,
                chargeAtStart,
                decimal.Parse(cap, CultureInfo.InvariantCulture),
                CapToPrice: false)),
            IncludeGrace = FinesGatewayResult<bool>.Read(includeGrace),
        };

        var result = await ExecuteAsync(new FakePatronAccountGateway(), estimates, Loan("2026-12-01T23:59:00+08:00"));

        var book = Assert.Single(result.Value!.LateBooks);
        Assert.Equal(10, book.DaysLate);
        Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), book.EstimatedFine);
    }

    /// <remarks>10 days late at 0.50 a day is 5.00 before any limit.</remarks>
    [Theory]
    [InlineData(true, "0", "3.00", "3.00")]
    [InlineData(true, "0", "4.99", "4.99")]
    [InlineData(true, "0", "5.00", "5.00")]
    [InlineData(true, "0", "10.00", "5.00")]
    [InlineData(true, "0", null, "5.00")]
    [InlineData(false, "0", "3.00", "5.00")]
    [InlineData(true, "4", "3.00", "3.00")]
    [InlineData(true, "2", "3.00", "2.00")]
    public async Task Rule_031_6_the_estimate_is_at_most_the_copys_price_when_the_rule_says_so(
        bool capToPrice,
        string cap,
        string? price,
        string expected)
    {
        var estimates = new FakeFineEstimateGateway
        {
            Rules = FinesGatewayResult<OverdueFineRules>.Read(
                new OverdueFineRules(0.5m, 0, 1, false, decimal.Parse(cap, CultureInfo.InvariantCulture), capToPrice)),
        };

        var result = await ExecuteAsync(
            new FakePatronAccountGateway(),
            estimates,
            Loan("2026-12-01T23:59:00+08:00", price: price is null ? null : decimal.Parse(price, CultureInfo.InvariantCulture)));

        var book = Assert.Single(result.Value!.LateBooks);
        Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), book.EstimatedFine);
        Assert.Equal(book.EstimatedFine, result.Value.LateBooksEstimate);
    }

    [Fact]
    public async Task Rule_1_a_staff_patron_is_not_found_and_nothing_else_is_read()
    {
        var account = new FakePatronAccountGateway();

        var result = await ExecuteAsync(account, new FakeFineEstimateGateway(), [], category: "S");

        Assert.Equal(PatronErrorDefinitions.NotFound, result.Error!.Definition);
        Assert.Empty(account.Calls);
    }

    [Fact]
    public async Task Koha_unavailable_for_the_account_is_a_koha_failure()
    {
        var account = new FakePatronAccountGateway { Account = FinesGatewayResult<PatronAccount>.Failed(FinesGatewayOutcome.Unavailable) };

        var result = await ExecuteAsync(account, new FakeFineEstimateGateway());

        Assert.Equal(KohaErrorDefinitions.Unavailable, result.Error!.Definition);
        Assert.Equal(FineOperationNames.Get, result.Error.Operation);
    }

    [Fact]
    public async Task Koha_unavailable_for_the_closed_days_is_a_koha_failure_and_nothing_is_returned_in_part()
    {
        var estimates = new FakeFineEstimateGateway
        {
            ClosedDaysAnswer = FinesGatewayResult<IReadOnlySet<DateOnly>>.Failed(FinesGatewayOutcome.Unavailable),
        };

        var result = await ExecuteAsync(new FakePatronAccountGateway(), estimates, Loan("2026-12-01T23:59:00+08:00"));

        Assert.Equal(KohaErrorDefinitions.Unavailable, result.Error!.Definition);
    }

    [Fact]
    public async Task Step_030_7_deferred_owed_sums_what_the_deferred_charges_still_owe_and_ignores_settled_and_foreign_charges()
    {
        var account = new FakePatronAccountGateway
        {
            Account = FinesGatewayResult<PatronAccount>.Read(FakePatronAccountGateway.AccountOf(
                6.5m,
                0m,
                owedCharges: new Dictionary<int, decimal> { [153] = 1.255m, [154] = 2m, [155] = 3.245m })),
        };

        var result = await new GetPatronFinesUseCase(
                new FinesPatronReader(
                    FinesPatrons.Patron(deferrals: [new(7, 153), new(8, 153), new(9, 155), new(10, 999)]),
                    FinesPatrons.Categories()),
                account,
                new FakeListPatronLoansGateway(ListPatronLoansGatewayResult.Listed([])),
                new LateLoanEstimator(new FakeFineEstimateGateway()),
                new FixedTimeProvider(Now))
            .ExecuteAsync(new GetPatronFinesRequest("42"), TestContext.Current.CancellationToken);

        Assert.Equal(4.5m, result.Value!.DeferredOwed);
        Assert.Equal(6.5m, result.Value.Owed);
    }

    private static CurrentLoan Loan(string dueAt, int itemId = 232, decimal? price = null) =>
        LoanRecords.Loan(itemId, "2026-11-20T10:00:00+08:00", dueAt, price: price);

    private static Task<ApplicationResult<PatronFinesResponse>> ExecuteAsync(
        FakePatronAccountGateway account,
        FakeFineEstimateGateway estimates,
        params CurrentLoan[] loans) =>
        ExecuteAsync(account, estimates, loans, "M3");

    private static Task<ApplicationResult<PatronFinesResponse>> ExecuteAsync(
        FakePatronAccountGateway account,
        FakeFineEstimateGateway estimates,
        CurrentLoan[] loans,
        string category) =>
        new GetPatronFinesUseCase(
                new FinesPatronReader(FinesPatrons.Patron(category), FinesPatrons.Categories()),
                account,
                new FakeListPatronLoansGateway(ListPatronLoansGatewayResult.Listed(loans)),
                new LateLoanEstimator(estimates),
                new FixedTimeProvider(Now))
            .ExecuteAsync(new GetPatronFinesRequest("42"), TestContext.Current.CancellationToken);
}
