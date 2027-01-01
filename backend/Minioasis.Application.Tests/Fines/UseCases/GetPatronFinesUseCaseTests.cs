using Minioasis.Application.Deposits.UseCases;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Fines.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Fines.UseCases;

public sealed class GetPatronFinesUseCaseTests
{
    [Fact]
    public async Task Rule_022_2_returns_the_amount_owed_and_the_unapplied_credit_rounded_from_one_read_of_the_account()
    {
        var account = new FakePatronAccountGateway { Account = Read(FakePatronAccountGateway.AccountOf(5.005m, 0.333m)) };

        var result = await ExecuteAsync(account);

        Assert.True(result.IsSuccess);
        Assert.Equal((5.01m, 0.33m), (result.Value.Owed, result.Value.UnappliedCredit));
        Assert.Equal(["account", "deposits", "taken"], account.Calls);
    }

    [Fact]
    public async Task Rule_037_2_payable_leaves_out_the_fines_of_books_still_on_loan_and_owed_keeps_them()
    {
        var account = new FakePatronAccountGateway
        {
            Account = Read(FakePatronAccountGateway.AccountOf(
                9.5m,
                0m,
                owedCharges:
                [
                    new OwedCharge(153, "OVERDUE", 4m, "UNRETURNED", 71),
                    new OwedCharge(154, "OVERDUE", 1.255m, "UNRETURNED", null),
                    new OwedCharge(155, "OVERDUE", 2m, "RETURNED", null),
                    new OwedCharge(156, "OVERDUE", 2.245m, null, null),
                ])),
        };

        var result = await ExecuteAsync(account);

        Assert.Equal(9.5m, result.Value!.Owed);
        Assert.Equal(5.5m, result.Value.Payable);
    }

    [Fact]
    public async Task Rule_037_2_payable_is_0_when_only_fines_of_books_still_on_loan_are_owed()
    {
        var account = new FakePatronAccountGateway
        {
            Account = Read(FakePatronAccountGateway.AccountOf(4m, 0m, owedCharges: [new OwedCharge(153, "OVERDUE", 4m, "UNRETURNED", 71)])),
        };

        var result = await ExecuteAsync(account);

        Assert.Equal((4m, 0m), (result.Value!.Owed, result.Value.Payable));
    }

    /// <summary>
    /// The deposits collected are 50, paid, and 30, of which 10 is owed, and 25.50 was taken: 50 + 20 − 25.50 = 44.50.
    /// </summary>
    [Fact]
    public async Task Brief_060_rule_1_the_deposit_held_is_what_was_paid_of_the_deposits_minus_what_was_taken_and_never_the_type_s_deposit()
    {
        var account = new FakePatronAccountGateway
        {
            DepositCharges =
            [
                FakePatronAccountGateway.ChargeOf("DEPOSIT", 50m, 0m, id: 1),
                FakePatronAccountGateway.ChargeOf("DEPOSIT", 30m, 10m, id: 2),
                FakePatronAccountGateway.ChargeOf("DEPOSIT_OUT", 25.50m, 0m, id: 3),
            ],
            TakenFromDeposit = [Taken(20m), Taken(5.50m)],
        };

        var result = await ExecuteAsync(account);

        Assert.Equal(new PatronDepositResponse(Held: 44.50m, Due: 50m, Unpaid: 10m, Unfinished: false), result.Value!.Deposit);
    }

    [Theory]
    [InlineData("M8", null, 80)]
    [InlineData("M3", "M8", 80)]
    [InlineData("M8", "M3", 50)]
    [InlineData("M3", "GONE", 50)]
    public async Task Brief_060_part_2_the_deposit_due_is_that_of_the_booked_type_or_else_of_the_patrons_type(string category, string? booked, int due)
    {
        var result = await ExecuteAsync(new FakePatronAccountGateway(), category, booked);

        Assert.Equal(new PatronDepositResponse(Held: 0m, Due: due, Unpaid: 0m, Unfinished: false), result.Value!.Deposit);
    }

    [Theory]
    [InlineData(50, true)]
    [InlineData(0, false)]
    public async Task Brief_060_part_3_no_deposit_is_due_for_a_terminated_patron_who_is_unfinished_while_a_deposit_is_held(int held, bool unfinished)
    {
        var account = new FakePatronAccountGateway();
        account.HoldDeposit(held);

        var result = await ExecuteAsync(account, termination: new PatronTermination(new DateOnly(2026, 11, 1), TerminationReason.DepositWithdrawn));

        Assert.Equal(new PatronDepositResponse(held, Due: 0m, Unpaid: 0m, unfinished), result.Value!.Deposit);
    }

    [Theory]
    [InlineData("DEPOSIT_OUT")]
    [InlineData("DONATION")]
    [InlineData("DEPOSIT_KEPT")]
    public async Task Brief_060_rules_6_and_8_a_charge_that_waits_for_its_credit_is_unfinished_and_owed_but_not_payable(string debitType)
    {
        var account = new FakePatronAccountGateway
        {
            Account = FakePatronAccountGateway.AccountOf(
                75m, 0m, owedCharges: [new OwedCharge(3, debitType, 20m, "", null), new OwedCharge(4, "DEPOSIT", 50m, "", null), new OwedCharge(5, "OVERDUE", 5m, "", null)]),
            DepositCharges = [FakePatronAccountGateway.ChargeOf(debitType, 20m, 20m, id: 3), FakePatronAccountGateway.ChargeOf("DEPOSIT", 50m, 50m, id: 4)],
        };

        var result = await ExecuteAsync(account);

        Assert.Equal((75m, 55m), (result.Value!.Owed, result.Value.Payable));
        Assert.Equal(new PatronDepositResponse(Held: 0m, Due: 50m, Unpaid: 50m, Unfinished: true), result.Value.Deposit);
    }

    [Fact]
    public async Task Rule_022_1_a_staff_patron_is_not_found_and_nothing_else_is_read()
    {
        var account = new FakePatronAccountGateway();

        var result = await ExecuteAsync(account, category: "S");

        Assert.Equal(PatronErrorDefinitions.NotFound, result.Error!.Definition);
        Assert.Empty(account.Calls);
    }

    private static AccountCredit Taken(decimal amount) =>
        new(9, new DateTimeOffset(2026, 12, 11, 10, 0, 0, TimeSpan.FromHours(8)), "FROM_DEPOSIT", amount, Note: null);

    private static PatronAccount Read(PatronAccount account) => account;

    private static Task<ApplicationResult<PatronFinesResponse>> ExecuteAsync(
        FakePatronAccountGateway account,
        string category = "M3",
        string? booked = null,
        PatronTermination? termination = null) =>
        new GetPatronFinesUseCase(
                new FinesPatronReader(FinesPatrons.Patron(category, booked, termination), FinesPatrons.Categories()),
                account,
                new DepositReader(account))
            .ExecuteAsync(new GetPatronFinesRequest("42"), TestContext.Current.CancellationToken);
}
