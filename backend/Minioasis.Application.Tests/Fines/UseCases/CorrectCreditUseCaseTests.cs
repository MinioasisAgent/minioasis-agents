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

/// <summary><c>correctCredit</c> (brief 061, rules 1 to 3, and the order of the checks in part 3).</summary>
public sealed class CorrectCreditUseCaseTests
{
    private static readonly PatronTermination Terminated = new(new DateOnly(2026, 11, 1), TerminationReason.DepositWithdrawn);

    [Theory]
    [InlineData("PAYMENT", 30, "PAYMENT_REVERSED")]
    [InlineData("PAYMENT", 12.5, "PAYMENT_REVERSED")]
    [InlineData("WRITEOFF", 30, "WAIVER_REVERSED")]
    public async Task Rules_2_and_3_one_charge_of_the_amount_with_the_note_corrects_a_payment_or_a_waiver(
        string creditType,
        decimal amount,
        string debitType)
    {
        var account = AccountOf(creditType, 30m);

        var result = await ExecuteAsync(account, amount, 30m, reason: " Recorded twice ");

        Assert.Equal("42", result.Value!.PatronId);
        Assert.Equal(["credit", "deposits", "taken", "add charge"], account.Calls);
        Assert.Equal([(debitType, amount, "Corrects entry 15: Recorded twice")], account.Added);
    }

    /// <summary>A payment is corrected in parts until nothing is left, and each part lowers what can still be corrected (rule 1).</summary>
    [Fact]
    public async Task Rule_1_a_payment_is_corrected_in_parts_until_nothing_is_left()
    {
        var koha = new InMemoryKoha();
        var staff = new StaffAtTheDesk(koha);
        var payment = koha.RecordCredit("PAYMENT", 30m, [koha.Charge("OVERDUE", 30m)]);

        Assert.Null(await staff.CorrectCreditAsync(payment, 10m));
        Assert.Equal(20m, Assert.Single(await staff.CreditsAsync()).Correctable);
        Assert.Equal("fines.correction_changed", await staff.CorrectCreditAsync(payment, 10m, shown: 30m));
        Assert.Null(await staff.CorrectCreditAsync(payment, 0.01m));
        Assert.Null(await staff.CorrectCreditAsync(payment, 19.99m));

        Assert.Equal(0m, Assert.Single(await staff.CreditsAsync()).Correctable);
        Assert.Equal("fines.correction_changed", await staff.CorrectCreditAsync(payment, 0.01m, shown: 0.01m));
        Assert.Equal((30m, 0m), (koha.Totals.Owed, koha.Totals.Unapplied));
        Assert.Equal(0m, (await staff.MoneyAsync()).Received);
    }

    [Fact]
    public async Task Rule_1_a_waiver_is_corrected_once()
    {
        var koha = new InMemoryKoha();
        var staff = new StaffAtTheDesk(koha);
        var waiver = koha.RecordCredit("WRITEOFF", 4m, [koha.Charge("OVERDUE", 4m)]);

        Assert.Null(await staff.CorrectCreditAsync(waiver));

        Assert.Equal(4m, koha.Totals.Owed);
        Assert.Equal("fines.correction_changed", await staff.CorrectCreditAsync(waiver, 4m, shown: 4m));
        Assert.Equal(0m, (await staff.MoneyAsync()).Waived);
    }

    /// <summary>The checks in the order of part 3: each case adds the cause of an earlier refusal to the later ones.</summary>
    [Theory]
    [InlineData(1, "fines.correction_changed")]
    [InlineData(2, "fines.not_correctable")]
    [InlineData(3, "deposits.unfinished")]
    [InlineData(4, "fines.credit_not_found")]
    [InlineData(5, "invalid_request")]
    public async Task Part_3_the_checks_run_in_the_order_of_the_brief_and_a_refusal_writes_nothing(int causes, string code)
    {
        var account = AccountOf(
            causes >= 2 ? "FROM_DEPOSIT" : "PAYMENT",
            30m,
            [ChargeOf("PAYMENT_REVERSED", 12.5m, 12.5m, "Corrects entry 15: Wrong"), .. causes >= 3 ? [ChargeOf("DEPOSIT_OUT", 30m, 30m)] : (AccountCharge[])[]]);
        account.Credit = causes >= 4 ? null : account.Credit;

        var result = await ExecuteAsync(account, causes >= 5 ? 30.01m : 30m, 30m);

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal(causes == 1 ? "17.50" : null, result.Error.Metadata.GetValueOrDefault("amount"));
        Assert.Equal(0, account.Writes);
        Assert.Equal(causes == 5, account.Calls.Count == 0);
    }

    /// <summary>
    /// Part 2, step 6, and part 5: a payment recorded twice leaves unapplied credit, and the payment can still be
    /// corrected. An unpaid deposit and a termination do not stop it either.
    /// </summary>
    [Fact]
    public async Task Part_3_unapplied_credit_an_unpaid_deposit_and_a_termination_do_not_stop_the_correction()
    {
        var account = AccountOf("PAYMENT", 30m, [ChargeOf("DEPOSIT", 50m, 50m, note: null)]);
        account.Account = FakePatronAccountGateway.AccountOf(0m, 30m);

        Assert.True((await ExecuteAsync(account, 30m, 30m, patron: FinesPatrons.Patron(termination: Terminated))).IsSuccess);
    }

    [Theory]
    [InlineData("FORGIVEN")]
    [InlineData("FROM_DEPOSIT")]
    [InlineData("DEPOSIT_OPENING")]
    [InlineData("OUT_REVERSED")]
    [InlineData("DONATION_REVERSED")]
    [InlineData("KEPT_REVERSED")]
    [InlineData("CREDIT")]
    public async Task Rule_1_no_other_credit_can_be_corrected(string creditType)
    {
        var account = AccountOf(creditType, 30m);

        Assert.Equal("fines.not_correctable", (await ExecuteAsync(account, 30m, 30m)).Error!.Definition.Code);
        Assert.Equal(0, account.Writes);
    }

    public static TheoryData<decimal?, decimal?> InvalidAmounts => new()
    {
        { null, 30m }, { 0m, 30m }, { -1m, 30m }, { 5.001m, 30m }, { 30.01m, 30m }, { 5m, null }, { 0.01m, 0m },
    };

    [Theory]
    [MemberData(nameof(InvalidAmounts))]
    public async Task Part_3_an_amount_not_above_0_with_more_than_two_decimals_or_above_correctable_is_refused_without_koha(decimal? amount, decimal? correctable)
    {
        var account = AccountOf("PAYMENT", 30m);

        Assert.Equal("invalid_request", (await ExecuteAsync(account, amount, correctable)).Error!.Definition.Code);
        Assert.Empty(account.Calls);
    }

    [Fact]
    public async Task Part_3_a_part_of_a_waiver_is_an_invalid_request()
    {
        var account = AccountOf("WRITEOFF", 30m);

        Assert.Equal("invalid_request", (await ExecuteAsync(account, 10m, 30m)).Error!.Definition.Code);
        Assert.Equal(0, account.Writes);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task Part_3_a_missing_reason_is_refused_without_koha(string? reason)
    {
        var account = AccountOf("PAYMENT", 30m);

        Assert.Equal("invalid_request", (await ExecuteAsync(account, 30m, 30m, reason)).Error!.Definition.Code);
        Assert.Equal("invalid_request", (await ExecuteAsync(account, 30m, 30m, new string('x', 201))).Error!.Definition.Code);
        Assert.Empty(account.Calls);
    }

    [Theory]
    [InlineData("credit")]
    [InlineData("deposits")]
    [InlineData("taken")]
    [InlineData("add charge")]
    public async Task A_failure_of_koha_is_passed_on_and_nothing_follows_it(string call)
    {
        var account = AccountOf("PAYMENT", 30m);
        account.Failures[call] = KohaFailure.Unavailable();

        await Assert.ThrowsAsync<KohaFailedException>(() => ExecuteAsync(account, 30m, 30m));

        Assert.Equal(call, account.Calls[^1]);
    }

    [Fact]
    public async Task Invalid_numbers_a_missing_patron_and_a_staff_patron_are_refused_without_reading_the_account()
    {
        var account = AccountOf("PAYMENT", 30m);

        ApplicationErrorDefinition[] refusals =
        [
            (await ExecuteAsync(account, 30m, 30m, patronId: "0")).Error!.Definition,
            (await ExecuteAsync(account, 30m, 30m, creditId: "x")).Error!.Definition,
            (await ExecuteAsync(account, 30m, 30m, patron: FinesPatrons.Missing())).Error!.Definition,
            (await ExecuteAsync(account, 30m, 30m, patron: FinesPatrons.Patron("S"))).Error!.Definition,
        ];

        Assert.Equal(
            [PatronErrorDefinitions.InvalidIdentifier, FineErrorDefinitions.InvalidIdentifier, PatronErrorDefinitions.NotFound, PatronErrorDefinitions.NotFound],
            refusals);
        Assert.Empty(account.Calls);
    }

    private static AccountCharge ChargeOf(string debitType, decimal amount, decimal owed, string? note = null) =>
        FakePatronAccountGateway.ChargeOf(debitType, amount, owed, id: 16) with
        {
            Note = note
        };

    /// <summary>An account with the credit 15 to correct and, among its charges, those given.</summary>
    private static FakePatronAccountGateway AccountOf(string creditType, decimal amount, AccountCharge[]? charges = null) => new()
    {
        Credit = new AccountCredit(15, new DateTimeOffset(2026, 12, 11, 10, 0, 0, TimeSpan.FromHours(8)), creditType, amount, Note: null),
        DepositCharges = charges ?? [],
    };

    private static Task<ApplicationResult<FinesRecordedResponse>> ExecuteAsync(
        FakePatronAccountGateway account,
        decimal? amount,
        decimal? correctable,
        string? reason = "Wrong",
        FakeGetPatronGateway? patron = null,
        string patronId = "42",
        string creditId = "15") =>
        new CorrectCreditUseCase(
                new FinesPatronReader(patron ?? FinesPatrons.Patron(), FinesPatrons.Categories()),
                account,
                new DepositReader(account))
            .ExecuteAsync(new CorrectCreditRequest(patronId, creditId, reason, amount, correctable), TestContext.Current.CancellationToken);
}
