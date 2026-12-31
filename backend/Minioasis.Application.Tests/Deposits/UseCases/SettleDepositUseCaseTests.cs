using Minioasis.Application.Deposits.Requests;
using Minioasis.Application.Deposits.UseCases;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Fines.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Deposits.UseCases;

/// <summary><c>settleDeposit</c> (brief 060, rules 2 and 3, and part 3). The patron's type M3 has the deposit 50.</summary>
public sealed class SettleDepositUseCaseTests
{
    private static readonly PatronTermination Termination = new(new DateOnly(2026, 11, 1), TerminationReason.DepositWithdrawn);

    [Fact]
    public async Task Rule_2_collecting_charges_the_difference_and_then_records_a_payment_that_names_only_that_charge()
    {
        var account = Account(held: 30m);

        var result = await ExecuteAsync(account, 20m);

        Assert.True(result.IsSuccess);
        Assert.Equal(["account", "deposits", "taken", "add charge", "pay"], account.Calls);
        Assert.Equal([("DEPOSIT", 20m, null)], account.Added);
        Assert.Equal(20m, account.WrittenAmount);
        Assert.Equal([FakePatronAccountGateway.FirstAddedCharge], account.PaidChargeIds);
    }

    [Fact]
    public async Task Rule_3_handing_back_charges_the_difference_and_then_takes_it_from_the_deposit_naming_only_that_charge()
    {
        var account = Account(held: 80.50m);

        var result = await ExecuteAsync(account, -30.50m);

        Assert.True(result.IsSuccess);
        Assert.Equal(["account", "deposits", "taken", "add charge", "take"], account.Calls);
        Assert.Equal([("DEPOSIT_OUT", 30.50m, null)], account.Added);
        Assert.Equal(30.50m, account.Taken!.Value.Amount);
        Assert.Equal([FakePatronAccountGateway.FirstAddedCharge], account.Taken.Value.ChargeIds);
    }

    [Fact]
    public async Task Part_2_the_difference_uses_the_deposit_of_the_booked_type()
    {
        var account = Account(held: 50m);

        var result = await ExecuteAsync(account, 30m, FinesPatrons.Patron(bookedCategory: "M8"));

        Assert.True(result.IsSuccess);
        Assert.Equal([("DEPOSIT", 30m, null)], account.Added);
    }

    [Theory]
    [InlineData(30, 19.99)]
    [InlineData(30, 20.01)]
    [InlineData(30, -20)]
    [InlineData(30, 0)]
    [InlineData(50, 0)]
    [InlineData(50, 50)]
    public async Task Part_3_another_difference_than_koha_gives_or_a_difference_of_0_is_refused_without_a_write(double held, double difference)
    {
        var account = Account((decimal)held);

        var result = await ExecuteAsync(account, (decimal)difference);

        Assert.Equal("deposits.changed", result.Error!.Definition.Code);
        Assert.Equal(0, account.Writes);
    }

    /// <summary>The difference is wrong in every case, so this also shows that these refusals come before <c>deposits.changed</c>.</summary>
    [Theory]
    [InlineData(0.5, "DEPOSIT_OUT", true, "fines.unapplied_credit")]
    [InlineData(0, "DEPOSIT_OUT", true, "deposits.unfinished")]
    [InlineData(0, "DEPOSIT", true, "patrons.terminated")]
    [InlineData(0, "DEPOSIT", false, "deposits.unpaid")]
    public async Task Part_3_the_conflicts_are_refused_in_this_order_without_a_write(double credit, string owedDebitType, bool terminated, string code)
    {
        var account = new FakePatronAccountGateway
        {
            Account = FakePatronAccountGateway.AccountOf(20m, (decimal)credit),
            DepositCharges = [FakePatronAccountGateway.ChargeOf(owedDebitType, 20m, 20m)],
        };

        var result = await ExecuteAsync(account, 7m, FinesPatrons.Patron(termination: terminated ? Termination : null));

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal(0, account.Writes);
    }

    [Theory]
    [InlineData("42", null, "invalid_request")]
    [InlineData("42", 20.001, "invalid_request")]
    [InlineData("0", 20.0, "patrons.invalid_identifier")]
    public async Task Part_3_an_invalid_request_is_refused_without_koha(string id, double? difference, string code)
    {
        var account = Account(held: 30m);
        var patron = FinesPatrons.Patron();

        var result = await ExecuteAsync(account, (decimal?)difference, patron, id);

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal(0, patron.Calls);
        Assert.Empty(account.Calls);
    }

    [Fact]
    public async Task A_patron_whom_koha_does_not_hold_and_a_staff_patron_are_not_found()
    {
        var account = Account(held: 30m);

        var missing = await ExecuteAsync(account, 20m, FinesPatrons.Missing());
        var staff = await ExecuteAsync(account, 20m, FinesPatrons.Patron("S"));

        Assert.Equal(["patrons.not_found", "patrons.not_found"], [missing.Error!.Definition.Code, staff.Error!.Definition.Code]);
        Assert.Empty(account.Calls);
    }

    private static FakePatronAccountGateway Account(decimal held)
    {
        var account = new FakePatronAccountGateway();
        account.HoldDeposit(held);
        return account;
    }

    private static Task<ApplicationResult<FinesRecordedResponse>> ExecuteAsync(
        FakePatronAccountGateway account,
        decimal? difference,
        FakeGetPatronGateway? patron = null,
        string id = "42") =>
        new SettleDepositUseCase(
                new FinesPatronReader(patron ?? FinesPatrons.Patron(), FinesPatrons.Categories()),
                account,
                new DepositReader(account),
                new DepositWithdrawal(account))
            .ExecuteAsync(new SettleDepositRequest(id, difference), TestContext.Current.CancellationToken);
}
