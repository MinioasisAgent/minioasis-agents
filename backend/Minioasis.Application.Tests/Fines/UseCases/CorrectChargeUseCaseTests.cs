using Minioasis.Application.Deposits.UseCases;
using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Deposits.TestDoubles;
using Minioasis.Application.Tests.Fines.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Minioasis.Application.Tests.Shared.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Fines.UseCases;

/// <summary>
/// <c>correctCharge</c> (brief 061, rules 1 to 4, and the order of the checks in part 3).
/// <see cref="Deposits.UseCases.HalfFinishedCorrectionTests"/> shows what happens when a write fails.
/// </summary>
public sealed class CorrectChargeUseCaseTests
{
    private const int Wrong = 15;

    private static readonly PatronTermination Terminated = new(new DateOnly(2026, 11, 1), TerminationReason.DepositWithdrawn);

    [Theory]
    [InlineData("DEPOSIT", "FROM_DEPOSIT")]
    [InlineData("DEPOSIT_OUT", "OUT_REVERSED")]
    [InlineData("DONATION", "DONATION_REVERSED")]
    [InlineData("DEPOSIT_KEPT", "KEPT_REVERSED")]
    public async Task Rules_2_and_3_an_unpaid_deposit_or_a_charge_that_waits_gets_one_credit_that_names_it_with_the_note(
        string debitType,
        string creditType)
    {
        var account = AccountOf(ChargeOf(debitType, 30m, 30m));

        var result = await ExecuteAsync(account, reason: "  Recorded twice\n");

        Assert.Equal("42", result.Value!.PatronId);
        Assert.Equal(["charge", "account", "deposits", "taken", "credit charge"], account.Calls);
        Assert.Equal([(creditType, 30m, Wrong, "Corrects entry 15: Recorded twice")], account.Credited);
    }

    [Theory]
    [InlineData("DEPOSIT_OUT", "OUT_REVERSED")]
    [InlineData("DONATION", "DONATION_REVERSED")]
    [InlineData("DEPOSIT_KEPT", "KEPT_REVERSED")]
    public async Task Rules_2_and_4_a_settled_charge_gets_a_deposit_charge_and_then_the_credit_that_names_the_new_charge_both_with_the_note(
        string debitType,
        string creditType)
    {
        var account = AccountOf(ChargeOf(debitType, 30m, 0m));

        var result = await ExecuteAsync(account, reason: "Not handed back");

        Assert.True(result.IsSuccess);
        Assert.Equal(["charge", "account", "deposits", "taken", "add charge", "credit charge"], account.Calls);
        Assert.Equal([("DEPOSIT", 30m, "Corrects entry 15: Not handed back")], account.Added);
        Assert.Equal([(creditType, 30m, FakePatronAccountGateway.FirstAddedCharge, "Corrects entry 15: Not handed back")], account.Credited);
    }

    /// <summary>The deposit held after each form (rules 3 and 4), on an account that also owes a fine.</summary>
    [Theory]
    [InlineData("DEPOSIT", false, 50, 0)]
    [InlineData("DEPOSIT_OUT", false, 50, 0)]
    [InlineData("DONATION", false, 50, 0)]
    [InlineData("DEPOSIT_KEPT", false, 50, 0)]
    [InlineData("DEPOSIT_OUT", true, 50, 1)]
    [InlineData("DONATION", true, 50, 1)]
    [InlineData("DEPOSIT_KEPT", true, 50, 1)]
    public async Task Rules_3_and_4_only_the_correction_of_a_settled_charge_raises_the_deposit_held_and_a_fine_stays_owed(
        string debitType,
        bool settled,
        int heldBefore,
        int raised)
    {
        var koha = new InMemoryKoha();
        koha.HoldDeposit(settled ? 80m : 50m);
        koha.Charge("OVERDUE", 4m);
        var wrong = koha.Charge(debitType, 30m);
        if (settled)
        {
            koha.RecordCredit("FROM_DEPOSIT", 30m, [wrong]);
        }

        Assert.Equal(heldBefore, koha.Totals.Held);

        Assert.Null(await new StaffAtTheDesk(koha).CorrectChargeAsync(wrong));

        Assert.Equal((heldBefore + (raised * 30m), 4m, 0m), (koha.Totals.Held, koha.Totals.Owed, koha.Totals.Unapplied));
        Assert.False((await new StaffAtTheDesk(koha).FinesTabAsync()).Deposit.Unfinished);
    }

    /// <summary>
    /// The checks in the order of part 3: each case adds the cause of an earlier refusal to all causes of the later ones.
    /// </summary>
    [Theory]
    [InlineData(1, "fines.not_correctable")]
    [InlineData(2, "deposits.unpaid")]
    [InlineData(3, "deposits.unfinished")]
    [InlineData(4, "fines.unapplied_credit")]
    [InlineData(5, "fines.charge_not_found")]
    [InlineData(6, "invalid_request")]
    public async Task Part_3_the_checks_run_in_the_order_of_the_brief_and_a_refusal_writes_nothing(int causes, string code)
    {
        List<AccountCharge> charges =
        [
            ChargeOf("DEPOSIT_OUT", 30m, 0m),
            ChargeOf("DEPOSIT", 30m, 0m, id: 16, note: "Corrects entry 15: Wrong"),
        ];
        if (causes >= 2)
        {
            charges.Add(ChargeOf("DEPOSIT", 50m, 50m, id: 17));
        }

        if (causes >= 3)
        {
            charges.Add(ChargeOf("DONATION", 10m, 10m, id: 18));
        }

        var account = AccountOf([.. charges]);
        account.Account = FakePatronAccountGateway.AccountOf(60m, causes >= 4 ? 12.5m : 0m);
        account.Charge = causes >= 5 ? null : account.Charge;

        var result = await ExecuteAsync(account, reason: causes >= 6 ? " " : "Wrong");

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal(causes == 4 ? "12.50" : null, result.Error.Metadata.GetValueOrDefault("amount"));
        Assert.Equal(0, account.Writes);
        Assert.Equal(causes == 6, account.Calls.Count == 0);
    }

    [Theory]
    [InlineData("DEPOSIT_OUT")]
    [InlineData("DONATION")]
    [InlineData("DEPOSIT_KEPT")]
    public async Task Part_3_a_charge_that_waits_is_corrected_while_the_movement_is_unfinished_a_deposit_is_unpaid_and_the_patron_is_terminated(
        string debitType)
    {
        var account = AccountOf(ChargeOf(debitType, 30m, 30m), ChargeOf("DEPOSIT", 50m, 50m, id: 17), ChargeOf("DEPOSIT", 30m, 30m, id: 18, note: "Corrects entry 9: Wrong"));

        var result = await ExecuteAsync(account, termination: Terminated);

        Assert.True(result.IsSuccess);
        Assert.Equal(Wrong, Assert.Single(account.Credited).ChargeId);
        Assert.Empty(account.Added);
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, null)]
    public async Task Part_3_an_unpaid_deposit_is_corrected_while_another_one_is_unpaid_and_also_for_a_terminated_patron(
        bool terminated,
        string? code)
    {
        var account = AccountOf(ChargeOf("DEPOSIT", 30m, 30m), ChargeOf("DEPOSIT", 50m, 50m, id: 17));

        var result = await ExecuteAsync(account, termination: terminated ? Terminated : null);

        Assert.Equal(code, result.Error?.Definition.Code);
        Assert.Equal("FROM_DEPOSIT", Assert.Single(account.Credited).CreditType);
    }

    [Fact]
    public async Task Part_3_an_unpaid_deposit_is_refused_while_a_movement_is_unfinished()
    {
        var account = AccountOf(ChargeOf("DEPOSIT", 30m, 30m), ChargeOf("DEPOSIT_OUT", 10m, 10m, id: 17));

        var result = await ExecuteAsync(account);

        Assert.Equal("deposits.unfinished", result.Error!.Definition.Code);
        Assert.Equal(0, account.Writes);
    }

    /// <summary>A terminated patron with a deposit held is unfinished (brief 060, rule 6), and Finish comes first.</summary>
    [Fact]
    public async Task Part_3_a_settled_entry_of_a_terminated_patron_with_a_deposit_held_is_refused_as_unfinished()
    {
        var account = AccountOf(ChargeOf("DEPOSIT_OUT", 30m, 0m), ChargeOf("DEPOSIT", 50m, 0m, id: 17));

        Assert.Equal("deposits.unfinished", (await ExecuteAsync(account, termination: Terminated)).Error!.Definition.Code);
        Assert.Equal(0, account.Writes);
    }

    [Theory]
    [InlineData("DEPOSIT", 30, 0)]
    [InlineData("DEPOSIT", 30, 29.99)]
    [InlineData("DEPOSIT_OUT", 30, 10)]
    [InlineData("OVERDUE", 30, 30)]
    [InlineData("OVERDUE", 30, 0)]
    [InlineData("ACCOUNT", 30, 30)]
    [InlineData("PAYMENT_REVERSED", 30, 30)]
    [InlineData("WAIVER_REVERSED", 30, 30)]
    [InlineData(null, 30, 30)]
    public async Task Rule_1_a_paid_or_partly_paid_entry_and_every_other_type_cannot_be_corrected(string? debitType, decimal amount, decimal owed)
    {
        var account = AccountOf(ChargeOf(debitType, amount, owed));

        Assert.Equal("fines.not_correctable", (await ExecuteAsync(account)).Error!.Definition.Code);
        Assert.Equal(0, account.Writes);
    }

    [Fact]
    public async Task Rule_1_a_settled_entry_of_a_terminated_patron_cannot_be_corrected()
    {
        var account = AccountOf(ChargeOf("DEPOSIT_OUT", 30m, 0m));

        Assert.Equal("fines.not_correctable", (await ExecuteAsync(account, termination: Terminated)).Error!.Definition.Code);
        Assert.Equal(0, account.Writes);
    }

    [Fact]
    public async Task Rule_1_the_deposit_charge_of_a_correction_cannot_be_corrected()
    {
        var account = AccountOf(ChargeOf("DEPOSIT", 30m, 0m, note: "Corrects entry 9: Wrong"));

        Assert.Equal("fines.not_correctable", (await ExecuteAsync(account)).Error!.Definition.Code);
        Assert.Equal(0, account.Writes);
    }

    /// <summary>The list was read before the entry was settled, so the last read before the write decides the form.</summary>
    [Fact]
    public async Task The_account_that_is_read_last_decides_and_not_the_first_read_of_the_charge()
    {
        var account = AccountOf(ChargeOf("DEPOSIT_OUT", 30m, 0m));
        account.Charge = ChargeOf("DEPOSIT_OUT", 30m, 30m);

        Assert.True((await ExecuteAsync(account)).IsSuccess);

        Assert.Single(account.Added);
    }

    [Theory]
    [InlineData("charge")]
    [InlineData("account")]
    [InlineData("deposits")]
    [InlineData("taken")]
    [InlineData("add charge")]
    public async Task A_failure_of_koha_is_passed_on_and_no_further_write_follows_it(string call)
    {
        var account = AccountOf(ChargeOf("DEPOSIT_OUT", 30m, 0m));
        account.Failures[call] = KohaFailure.Unavailable();

        await Assert.ThrowsAsync<KohaFailedException>(() => ExecuteAsync(account));

        Assert.Equal(call, account.Calls[^1]);
        Assert.Empty(account.Credited);
    }

    public static TheoryData<string?, bool> Reasons => new()
    {
        { null, false }, { "", false }, { " \n ", false }, { new string('x', 201), false }, { new string('x', 200), true }, { "x", true },
    };

    [Theory]
    [MemberData(nameof(Reasons))]
    public async Task Part_3_the_reason_has_1_to_200_characters_after_trimming(string? reason, bool accepted)
    {
        var account = AccountOf(ChargeOf("DEPOSIT", 30m, 30m));

        var result = await ExecuteAsync(account, reason: reason);

        Assert.Equal(accepted ? null : RequestErrorDefinitions.InvalidRequest, result.Error?.Definition);
        Assert.Equal(accepted ? 1 : 0, account.Writes);
    }

    [Fact]
    public async Task Invalid_numbers_a_missing_patron_and_a_staff_patron_are_refused_without_reading_the_account()
    {
        var account = AccountOf(ChargeOf("DEPOSIT", 30m, 30m));

        ApplicationErrorDefinition[] refusals =
        [
            (await ExecuteAsync(account, patronId: "0")).Error!.Definition,
            (await ExecuteAsync(account, chargeId: "x")).Error!.Definition,
            (await ExecuteAsync(account, patron: FinesPatrons.Missing())).Error!.Definition,
            (await ExecuteAsync(account, patron: FinesPatrons.Patron("S"))).Error!.Definition,
        ];

        Assert.Equal(
            [PatronErrorDefinitions.InvalidIdentifier, FineErrorDefinitions.InvalidIdentifier, PatronErrorDefinitions.NotFound, PatronErrorDefinitions.NotFound],
            refusals);
        Assert.Empty(account.Calls);
    }

    private static AccountCharge ChargeOf(string? debitType, decimal amount, decimal owed, int id = Wrong, string? note = null) =>
        FakePatronAccountGateway.ChargeOf(debitType, amount, owed, id) with
        {
            Note = note
        };

    /// <summary>An account whose first charge is the one to correct.</summary>
    private static FakePatronAccountGateway AccountOf(params AccountCharge[] charges) => new()
    {
        Account = FakePatronAccountGateway.AccountOf(charges.Sum(charge => charge.Owed), 0m),
        Charge = charges[0],
        DepositCharges = [.. charges.Where(charge => charge.DebitType is "DEPOSIT" or "DEPOSIT_OUT" or "DONATION" or "DEPOSIT_KEPT" or "PAYMENT_REVERSED" or "WAIVER_REVERSED")],
    };

    private static Task<ApplicationResult<FinesRecordedResponse>> ExecuteAsync(
        FakePatronAccountGateway account,
        string? reason = "Wrong",
        PatronTermination? termination = null,
        FakeGetPatronGateway? patron = null,
        string patronId = "42",
        string chargeId = "15") =>
        new CorrectChargeUseCase(
                new FinesPatronReader(patron ?? FinesPatrons.Patron(termination: termination), FinesPatrons.Categories()),
                account,
                new DepositReader(account))
            .ExecuteAsync(new CorrectChargeRequest(patronId, chargeId, reason), TestContext.Current.CancellationToken);
}
