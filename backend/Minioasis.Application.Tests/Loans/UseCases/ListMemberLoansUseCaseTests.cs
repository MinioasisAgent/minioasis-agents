using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Members.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Loans.TestDoubles;
using System.Globalization;
using Xunit;

namespace Minioasis.Application.Tests.Loans.UseCases;

public sealed class ListMemberLoansUseCaseTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-09T04:00:00Z", CultureInfo.InvariantCulture);

    [Fact]
    public async Task Rule_007_9_orders_the_loans_by_exact_checkout_date_time_latest_first_then_by_item_number()
    {
        // 40 was lent last and is due first, and 7 was lent after the books of 1 December and is due after them, so
        // the due date in either direction gives another order. 12 and 11 were lent on the same day, 12 later, so the
        // time of day counts and not only the calendar date. 31 and 30 were lent in the same second and are given in
        // the wrong order, so the item number decides between them.
        var gateway = new FakeListMemberLoansGateway(ListMemberLoansGatewayResult.Listed(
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
        Assert.Equal(42, gateway.LastMemberId!.Value);
    }

    [Fact]
    public async Task Rule_007_7_gives_the_calendar_dates_of_kohas_date_times_without_converting_them()
    {
        var gateway = new FakeListMemberLoansGateway(ListMemberLoansGatewayResult.Listed(
        [
            LoanRecords.Loan(232, "2026-12-09T00:21:46+08:00", "2026-12-23T23:59:00+08:00", barcode: null, title: null),
        ]));

        var result = await ExecuteAsync(gateway, "42");

        Assert.Equal(
            new LoanResponse("232", "1232", null, null, new DateOnly(2026, 12, 9), new DateOnly(2026, 12, 23), Overdue: false),
            Assert.Single(result.Value!.Loans));
    }

    [Theory]
    [InlineData("2026-12-09T11:59:59+08:00", true)]
    [InlineData("2026-12-09T12:00:00+08:00", false)]
    [InlineData("2026-12-09T23:59:00+08:00", false)]
    [InlineData("2026-12-08T23:59:00+08:00", true)]
    public async Task Rule_007_8_a_loan_is_overdue_when_its_due_date_time_is_earlier_than_now(string dueAt, bool overdue)
    {
        var gateway = new FakeListMemberLoansGateway(ListMemberLoansGatewayResult.Listed(
        [
            LoanRecords.Loan(232, "2026-12-01T10:00:00+08:00", dueAt),
        ]));

        var result = await ExecuteAsync(gateway, "42");

        Assert.Equal(overdue, Assert.Single(result.Value!.Loans).Overdue);
    }

    [Fact]
    public async Task Returns_an_empty_list_for_a_member_without_loans()
    {
        var result = await ExecuteAsync(new FakeListMemberLoansGateway(ListMemberLoansGatewayResult.Listed([])), "42");

        Assert.Empty(result.Value!.Loans);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("01")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("2147483648")]
    public async Task Refuses_an_invalid_member_id_without_calling_koha(string id)
    {
        var gateway = new FakeListMemberLoansGateway(ListMemberLoansGatewayResult.Listed([]));

        var result = await ExecuteAsync(gateway, id);

        Assert.Same(MemberErrorDefinitions.InvalidIdentifier, result.Error!.Definition);
        Assert.Equal("loans.list", result.Error.Operation);
        Assert.Equal(0, gateway.Calls);
    }

    [Fact]
    public async Task Reports_a_member_that_koha_does_not_have_as_not_found_with_its_number()
    {
        var result = await ExecuteAsync(
            new FakeListMemberLoansGateway(ListMemberLoansGatewayResult.Failed(ListMemberLoansOutcome.MemberNotFound)),
            "77");

        Assert.Same(MemberErrorDefinitions.NotFound, result.Error!.Definition);
        Assert.Equal("77", result.Error.Metadata["id"]);
    }

    [Theory]
    [InlineData(ListMemberLoansOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListMemberLoansOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListMemberLoansOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_007_10_each_failure_of_koha_gives_its_error_and_no_loans(ListMemberLoansOutcome outcome, string code)
    {
        var result = await ExecuteAsync(new FakeListMemberLoansGateway(ListMemberLoansGatewayResult.Failed(outcome)), "42");

        Assert.False(result.IsSuccess);
        Assert.Null(result.Value);
        Assert.Equal(code, result.Error.Definition.Code);
        Assert.Equal("loans.list", result.Error.Operation);
    }

    private static Task<ApplicationResult<MemberLoansResponse>> ExecuteAsync(FakeListMemberLoansGateway gateway, string id) =>
        new ListMemberLoansUseCase(gateway, new FixedTimeProvider(Now))
            .ExecuteAsync(new ListMemberLoansRequest(id), TestContext.Current.CancellationToken);
}
