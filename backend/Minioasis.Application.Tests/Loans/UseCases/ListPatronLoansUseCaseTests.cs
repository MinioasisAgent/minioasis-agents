using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Loans.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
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
        var gateway = new FakeListPatronLoansGateway(ListPatronLoansGatewayResult.Listed(
        [
            LoanRecords.Loan(11, "2026-12-01T10:00:00+08:00", "2026-12-23T23:59:00+08:00"),
            LoanRecords.Loan(31, "2026-12-01T08:30:00+08:00", "2026-12-23T23:59:00+08:00"),
            LoanRecords.Loan(7, "2026-12-05T09:00:00+08:00", "2027-01-05T23:59:00+08:00"),
            LoanRecords.Loan(40, "2026-12-09T09:00:00+08:00", "2026-12-16T23:59:00+08:00"),
            LoanRecords.Loan(30, "2026-12-01T08:30:00+08:00", "2026-12-23T23:59:00+08:00"),
            LoanRecords.Loan(12, "2026-12-01T18:00:00+08:00", "2026-12-23T23:59:00+08:00"),
        ]));

        var result = await ExecuteAsync(gateway, "42");

        Assert.True(result.IsSuccess);
        Assert.Equal(["40", "7", "12", "11", "30", "31"], result.Value.Loans.Select(loan => loan.ItemId));
        Assert.Equal(42, gateway.LastPatronId!.Value);
    }

    [Fact]
    public async Task Rule_007_7_gives_the_calendar_dates_of_kohas_date_times_without_converting_them()
    {
        var gateway = new FakeListPatronLoansGateway(ListPatronLoansGatewayResult.Listed(
        [
            LoanRecords.Loan(232, "2026-12-09T00:21:46+08:00", "2026-12-23T23:59:00+08:00", barcode: null, title: null),
        ]));

        var result = await ExecuteAsync(gateway, "42");

        Assert.Equal(
            new LoanResponse("232", "1232", null, null, new DateOnly(2026, 12, 9), new DateOnly(2026, 12, 23), Overdue: false, Renewals: 0),
            Assert.Single(result.Value!.Loans));
    }

    [Theory]
    [InlineData("2026-12-09T11:59:59+08:00", true)]
    [InlineData("2026-12-09T12:00:00+08:00", false)]
    [InlineData("2026-12-09T23:59:00+08:00", false)]
    [InlineData("2026-12-08T23:59:00+08:00", true)]
    public async Task Rule_007_8_a_loan_is_overdue_when_its_due_date_time_is_earlier_than_now(string dueAt, bool overdue)
    {
        var gateway = new FakeListPatronLoansGateway(ListPatronLoansGatewayResult.Listed(
        [
            LoanRecords.Loan(232, "2026-12-01T10:00:00+08:00", dueAt),
        ]));

        var result = await ExecuteAsync(gateway, "42");

        Assert.Equal(overdue, Assert.Single(result.Value!.Loans).Overdue);
    }

    [Fact]
    public async Task Returns_an_empty_list_for_a_patron_without_loans()
    {
        var result = await ExecuteAsync(new FakeListPatronLoansGateway(ListPatronLoansGatewayResult.Listed([])), "42");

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
        var gateway = new FakeListPatronLoansGateway(ListPatronLoansGatewayResult.Listed([]));
        var patrons = new FakeGetPatronGateway(GetPatronGatewayResult.Found(LoanRecords.Patron()));

        var result = await ExecuteAsync(gateway, id, patrons);

        Assert.Same(PatronErrorDefinitions.InvalidIdentifier, result.Error!.Definition);
        Assert.Equal("loans.list", result.Error.Operation);
        Assert.Equal(0, gateway.Calls);
        Assert.Equal(0, patrons.Calls);
    }

    [Fact]
    public async Task Reports_a_patron_that_koha_removed_before_the_read_of_the_loans_as_not_found_with_its_number()
    {
        var result = await ExecuteAsync(
            new FakeListPatronLoansGateway(ListPatronLoansGatewayResult.Failed(ListPatronLoansOutcome.PatronNotFound)),
            "77");

        Assert.Same(PatronErrorDefinitions.NotFound, result.Error!.Definition);
        Assert.Equal("77", result.Error.Metadata["id"]);
    }

    [Theory]
    [InlineData(ListPatronLoansOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListPatronLoansOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListPatronLoansOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_007_10_each_failure_of_koha_gives_its_error_and_no_loans(ListPatronLoansOutcome outcome, string code)
    {
        var result = await ExecuteAsync(new FakeListPatronLoansGateway(ListPatronLoansGatewayResult.Failed(outcome)), "42");

        Assert.False(result.IsSuccess);
        Assert.Null(result.Value);
        Assert.Equal(code, result.Error.Definition.Code);
        Assert.Equal("loans.list", result.Error.Operation);
    }

    [Fact]
    public async Task Rule_021_9_each_loan_carries_kohas_renewal_count()
    {
        var gateway = new FakeListPatronLoansGateway(ListPatronLoansGatewayResult.Listed(
        [
            LoanRecords.Loan(232, "2026-12-01T10:00:00+08:00", "2026-12-23T23:59:00+08:00", renewals: 2),
        ]));

        var result = await ExecuteAsync(gateway, "42");

        Assert.Equal(2, Assert.Single(result.Value!.Loans).Renewals);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(0)]
    [InlineData(null)]
    public async Task Rule_021_10_gives_the_renewals_of_the_patrons_type_as_the_gateway_read_them(int? renewalsAllowed)
    {
        var patrons = new FakeGetPatronGateway(GetPatronGatewayResult.Found(LoanRecords.Patron(patronTypeId: "M3")));
        var renewals = new FakeGetRenewalsAllowedGateway(GetRenewalsAllowedGatewayResult.Read(renewalsAllowed));

        var result = await ExecuteAsync(Listed(), "42", patrons, renewals);

        Assert.True(result.IsSuccess);
        Assert.Equal(renewalsAllowed, result.Value.RenewalsAllowed);
        Assert.Equal("M3", renewals.LastPatronTypeCode);
        Assert.Equal(42, patrons.LastPatronId!.Value);
    }

    [Fact]
    public async Task Rule_021_10_a_patron_without_a_type_has_no_renewal_number_and_no_rule_is_read()
    {
        var patrons = new FakeGetPatronGateway(GetPatronGatewayResult.Found(LoanRecords.Patron(patronTypeId: null)));
        var renewals = new FakeGetRenewalsAllowedGateway(GetRenewalsAllowedGatewayResult.Read(2));

        var result = await ExecuteAsync(Listed(), "42", patrons, renewals);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.RenewalsAllowed);
        Assert.Equal(0, renewals.Calls);
    }

    [Fact]
    public async Task Rule_021_10_reads_the_patron_first_and_a_patron_that_koha_does_not_have_reads_nothing_else()
    {
        var patrons = new FakeGetPatronGateway(GetPatronGatewayResult.Failed(GetPatronOutcome.NotFound));
        var renewals = new FakeGetRenewalsAllowedGateway(GetRenewalsAllowedGatewayResult.Read(2));
        var loans = Listed();

        var result = await ExecuteAsync(loans, "77", patrons, renewals);

        Assert.Same(PatronErrorDefinitions.NotFound, result.Error!.Definition);
        Assert.Equal("77", result.Error.Metadata["id"]);
        Assert.Equal(0, renewals.Calls);
        Assert.Equal(0, loans.Calls);
    }

    [Theory]
    [InlineData(GetPatronOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(GetPatronOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(GetPatronOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_021_11_a_failed_read_of_the_patron_gives_its_error_and_no_loans(GetPatronOutcome outcome, string code)
    {
        var loans = Listed();

        var result = await ExecuteAsync(loans, "42", new FakeGetPatronGateway(GetPatronGatewayResult.Failed(outcome)));

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("loans.list", result.Error.Operation);
        Assert.Equal(0, loans.Calls);
    }

    [Theory]
    [InlineData(GetRenewalsAllowedOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(GetRenewalsAllowedOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(GetRenewalsAllowedOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_021_11_a_failed_read_of_the_renewal_rule_gives_its_error_and_no_loans(GetRenewalsAllowedOutcome outcome, string code)
    {
        var loans = Listed();

        var result = await ExecuteAsync(loans, "42", renewals: new FakeGetRenewalsAllowedGateway(GetRenewalsAllowedGatewayResult.Failed(outcome)));

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("loans.list", result.Error.Operation);
        Assert.Equal(0, loans.Calls);
    }

    private static FakeListPatronLoansGateway Listed() => new(ListPatronLoansGatewayResult.Listed([]));

    private static Task<ApplicationResult<PatronLoansResponse>> ExecuteAsync(
        FakeListPatronLoansGateway loans,
        string id,
        FakeGetPatronGateway? patrons = null,
        FakeGetRenewalsAllowedGateway? renewals = null) =>
        new ListPatronLoansUseCase(
                patrons ?? new FakeGetPatronGateway(GetPatronGatewayResult.Found(LoanRecords.Patron())),
                renewals ?? new FakeGetRenewalsAllowedGateway(GetRenewalsAllowedGatewayResult.Read(2)),
                loans,
                new FixedTimeProvider(Now))
            .ExecuteAsync(new ListPatronLoansRequest(id), TestContext.Current.CancellationToken);
}
