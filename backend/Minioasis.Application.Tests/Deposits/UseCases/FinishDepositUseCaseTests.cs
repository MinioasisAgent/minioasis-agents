using Minioasis.Application.Deposits.Requests;
using Minioasis.Application.Deposits.UseCases;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Fines.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Deposits.UseCases;

/// <summary>
/// <c>finishDeposit</c> (brief 060, rule 7, and part 3). <see cref="HalfFinishedDepositTests"/> shows what it does
/// after each half-finished action.
/// </summary>
public sealed class FinishDepositUseCaseTests
{
    private const int Fine = 153;

    [Fact]
    public async Task Rule_7_a_hand_back_gets_only_its_missing_credit()
    {
        var account = new FakePatronAccountGateway
        {
            DepositCharges = [FakePatronAccountGateway.ChargeOf("DEPOSIT", 80m, 0m, id: 1), FakePatronAccountGateway.ChargeOf("DEPOSIT_OUT", 30m, 30m, id: 2)],
        };

        var result = await ExecuteAsync(account, termination: null);

        Assert.True(result.IsSuccess);
        Assert.Equal(["account", "deposits", "taken", "take"], account.Calls);
        Assert.Equal(30m, account.Taken!.Value.Amount);
        Assert.Equal([2], account.Taken.Value.ChargeIds);
    }

    /// <summary>
    /// The patron donated 20 of 50 while owing 12.50, and then Koha gained another fine of 25. Only 12.50 is left to
    /// donate, and nothing to hand back, so the entries never take out more than the deposit held.
    /// </summary>
    [Fact]
    public async Task Rule_7_a_fine_added_after_the_termination_lowers_the_donation_and_what_is_handed_back()
    {
        var account = Holding50(new OwedCharge(Fine, "OVERDUE", 12.50m, null, null), new OwedCharge(154, "MANUAL", 25m, null, null));

        var result = await ExecuteAsync(account, new PatronTermination(new DateOnly(2026, 11, 1), TerminationReason.DepositDonated, Donated: 20m));

        Assert.True(result.IsSuccess);
        Assert.Equal([("DONATION", 12.50m, null)], account.Added);
        Assert.Equal(50m, account.Taken!.Value.Amount);
        Assert.Equal([Fine, 154, FakePatronAccountGateway.FirstAddedCharge], account.Taken.Value.ChargeIds);
    }

    /// <summary>Without its reason, a termination edited in Koha does not say where the deposit went.</summary>
    [Fact]
    public async Task Rule_7_a_termination_whose_reason_cannot_be_read_is_an_invalid_answer_of_koha_and_nothing_is_written()
    {
        var account = Holding50();

        var result = await ExecuteAsync(account, new PatronTermination(null, null));

        Assert.Equal("koha.invalid_response", result.Error!.Definition.Code);
        Assert.Equal(0, account.Writes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Part_3_nothing_to_finish_is_refused_without_a_write(bool terminated)
    {
        var account = new FakePatronAccountGateway();
        account.HoldDeposit(terminated ? 0m : 50m);

        var result = await ExecuteAsync(account, terminated ? new PatronTermination(new DateOnly(2026, 11, 1), TerminationReason.RulesBroken) : null);

        Assert.Equal("deposits.nothing_to_finish", result.Error!.Definition.Code);
        Assert.Equal(0, account.Writes);
    }

    /// <summary>
    /// Koha recorded a charge a second time after the backend stopped waiting for it, or the maintainer applied the
    /// credit to a fine and not to the kept deposit. The deposit held cannot cover what waits, and the type's deposit of
    /// 50 plays no part.
    /// </summary>
    [Theory]
    [InlineData(TerminationReason.DepositWithdrawn, 0, "DEPOSIT_OUT", 1)]
    [InlineData(TerminationReason.DepositWithdrawn, 50, "DEPOSIT_OUT", 2)]
    [InlineData(TerminationReason.DepositDonated, 50, "DONATION", 2)]
    [InlineData(TerminationReason.RulesBroken, 0, "DEPOSIT_KEPT", 1)]
    [InlineData(null, 20, "DEPOSIT_OUT", 1)]
    public async Task Part_3_waiting_charges_above_the_deposit_held_cannot_be_finished_and_nothing_is_written(
        TerminationReason? reason,
        int held,
        string debitType,
        int waiting)
    {
        var account = Waiting(held, [.. Enumerable.Repeat((debitType, 30m), waiting)]);

        var result = await ExecuteAsync(account, reason is null ? null : new PatronTermination(new DateOnly(2026, 11, 1), reason));

        Assert.Equal("deposits.cannot_finish", result.Error!.Definition.Code);
        Assert.Equal(0, account.Writes);
    }

    [Fact]
    public async Task Part_3_waiting_charges_one_cent_above_the_deposit_held_cannot_be_finished_and_nothing_is_written()
    {
        var account = Waiting(50.00m, ("DEPOSIT_OUT", 50.01m));

        var result = await ExecuteAsync(account, termination: null);

        Assert.Equal("deposits.cannot_finish", result.Error?.Definition.Code);
        Assert.Equal(0, account.Writes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Rule_7_waiting_charges_equal_to_the_deposit_held_are_finished_with_one_credit(bool terminated)
    {
        var account = terminated ? Waiting(50m, ("DONATION", 20m), ("DEPOSIT_OUT", 30m)) : Waiting(50m, ("DEPOSIT_OUT", 50m));

        var result = await ExecuteAsync(
            account, terminated ? new PatronTermination(new DateOnly(2026, 11, 1), TerminationReason.DepositDonated, Donated: 20m) : null);

        Assert.True(result.IsSuccess);
        Assert.Empty(account.Added);
        Assert.Equal(50m, account.Taken!.Value.Amount);
        Assert.Equal(terminated ? [201, 202] : [201], account.Taken.Value.ChargeIds);
        Assert.Equal(1, account.Writes);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Part_3_unapplied_credit_is_refused_first_with_its_amount_and_without_a_write(bool unfinished)
    {
        var account = new FakePatronAccountGateway
        {
            Account = FakePatronAccountGateway.AccountOf(30m, 30m),
            DepositCharges = unfinished ? [FakePatronAccountGateway.ChargeOf("DEPOSIT_OUT", 30m, 30m)] : [],
        };

        var result = await ExecuteAsync(account, termination: null);

        Assert.Equal("fines.unapplied_credit", result.Error!.Definition.Code);
        Assert.Equal("30.00", result.Error.Metadata["amount"]);
        Assert.Equal(0, account.Writes);
    }

    [Fact]
    public async Task An_invalid_patron_number_a_missing_patron_and_a_staff_patron_are_refused_without_reading_the_account()
    {
        var account = new FakePatronAccountGateway();

        var invalid = await ExecuteAsync(account, FinesPatrons.Patron(), id: "0");
        var missing = await ExecuteAsync(account, FinesPatrons.Missing());
        var staff = await ExecuteAsync(account, FinesPatrons.Patron("S"));

        Assert.Equal(
            ["patrons.invalid_identifier", "patrons.not_found", "patrons.not_found"],
            [invalid.Error!.Definition.Code, missing.Error!.Definition.Code, staff.Error!.Definition.Code]);
        Assert.Empty(account.Calls);
    }

    private static FakePatronAccountGateway Holding50(params OwedCharge[] owed)
    {
        var account = new FakePatronAccountGateway { Account = FakePatronAccountGateway.AccountOf(owed.Sum(charge => charge.Owed), 0m, owedCharges: owed) };
        account.HoldDeposit(50m);
        return account;
    }

    /// <summary>A deposit held, and charges numbered from 201 that wait for their credit.</summary>
    private static FakePatronAccountGateway Waiting(decimal held, params (string DebitType, decimal Amount)[] waiting)
    {
        List<AccountCharge> charges = [.. waiting.Select((charge, index) => FakePatronAccountGateway.ChargeOf(charge.DebitType, charge.Amount, charge.Amount, id: 201 + index))];
        return new FakePatronAccountGateway
        {
            Account = FakePatronAccountGateway.AccountOf(
                charges.Sum(charge => charge.Owed),
                0m,
                owedCharges: [.. charges.Select(charge => new OwedCharge(charge.Id, charge.DebitType, charge.Owed, null, null))]),
            DepositCharges = [FakePatronAccountGateway.ChargeOf("DEPOSIT", held, 0m, id: 90), .. charges],
        };
    }

    private static Task<ApplicationResult<FinesRecordedResponse>> ExecuteAsync(FakePatronAccountGateway account, PatronTermination? termination) =>
        ExecuteAsync(account, FinesPatrons.Patron(termination: termination));

    private static Task<ApplicationResult<FinesRecordedResponse>> ExecuteAsync(
        FakePatronAccountGateway account,
        FakeGetPatronGateway patron,
        string id = "42") =>
        new FinishDepositUseCase(
                new FinesPatronReader(patron, FinesPatrons.Categories()),
                account,
                new DepositReader(account),
                new DepositWithdrawal(account))
            .ExecuteAsync(new FinishDepositRequest(id), TestContext.Current.CancellationToken);
}
