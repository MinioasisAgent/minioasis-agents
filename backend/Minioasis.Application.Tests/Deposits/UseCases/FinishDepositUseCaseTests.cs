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
