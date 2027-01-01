using Minioasis.Application.Deposits.Errors;
using Minioasis.Application.Deposits.UseCases;
using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Notices.Models;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Fines.TestDoubles;
using Minioasis.Application.Tests.Loans.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Minioasis.Application.Tests.Reservations.TestDoubles;
using Minioasis.Application.Tests.Shared.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Patrons.UseCases;

/// <summary><c>terminatePatron</c> (brief 030, rules 6 and 7, decision 7, and part 5).</summary>
public sealed class TerminatePatronUseCaseTests
{
    private const string Explanation = "Damaged a book";

    /// <summary>The number of the one fine that <see cref="Owing"/> gives the patron.</summary>
    private const int Fine = 153;

    [Fact]
    public async Task Brief_060_rule_5_withdrawn_stores_the_attribute_hands_back_what_the_fines_leave_and_takes_the_whole_deposit()
    {
        var harness = new Harness { Account = Owing(12.5m) };

        var result = await harness.ExecuteAsync("deposit_withdrawn", 12.5m);

        Assert.Equal(new TerminationResponse(TerminationPayment.None, StoppedAt: null), result.Value);
        Assert.Equal(["terminate 2026-12-12 DepositWithdrawn"], harness.Marks.Writes);
        Assert.Equal(["account", "deposits", "taken", "add charge", "take"], harness.Accounts.Calls);
        Assert.Equal([("DEPOSIT_OUT", 37.5m, null)], harness.Accounts.Added);
        Assert.Equal(50m, harness.Accounts.Taken!.Value.Amount);
        Assert.Equal([Fine, FakePatronAccountGateway.FirstAddedCharge], harness.Accounts.Taken.Value.ChargeIds);
    }

    [Fact]
    public async Task Brief_060_rule_5_donated_records_the_donation_then_what_is_handed_back_and_then_the_credit_that_names_every_charge()
    {
        var harness = new Harness { Account = Owing(12.5m) };

        var result = await harness.ExecuteAsync("deposit_donated", 12.5m, donated: 20m);

        Assert.Equal(new TerminationResponse(TerminationPayment.None, StoppedAt: null), result.Value);
        Assert.Equal(["terminate 2026-12-12 DepositDonated [20]"], harness.Marks.Writes);
        Assert.Equal(["account", "deposits", "taken", "add charge", "add charge", "take"], harness.Accounts.Calls);
        Assert.Equal([("DONATION", 20m, null), ("DEPOSIT_OUT", 17.5m, null)], harness.Accounts.Added);
        Assert.Equal(50m, harness.Accounts.Taken!.Value.Amount);
        Assert.Equal(
            [Fine, FakePatronAccountGateway.FirstAddedCharge, FakePatronAccountGateway.FirstAddedCharge + 1],
            harness.Accounts.Taken.Value.ChargeIds);
    }

    [Fact]
    public async Task Brief_060_rule_5_the_whole_rest_may_be_donated_and_then_nothing_is_handed_back()
    {
        var harness = new Harness { Account = Owing(12.5m) };

        // 37.50 is the whole deposit held minus the amount owed, the highest amount allowed.
        var result = await harness.ExecuteAsync("deposit_donated", 12.5m, donated: 37.5m);

        Assert.True(result.IsSuccess);
        Assert.Equal([("DONATION", 37.5m, null)], harness.Accounts.Added);
    }

    [Fact]
    public async Task Brief_060_rule_5_the_patron_pays_only_what_the_deposit_does_not_cover()
    {
        var harness = new Harness { Account = Owing(62.5m) };

        var result = await harness.ExecuteAsync("deposit_withdrawn", 62.5m);

        Assert.Equal(new TerminationResponse(TerminationPayment.Recorded, StoppedAt: null), result.Value);
        Assert.Equal(["account", "deposits", "taken", "take", "pay"], harness.Accounts.Calls);
        Assert.Equal((50m, Fine), (harness.Accounts.Taken!.Value.Amount, Assert.Single(harness.Accounts.Taken.Value.ChargeIds)));
        Assert.Equal((12.5m, Fine), (harness.Accounts.WrittenAmount, Assert.Single(harness.Accounts.PaidChargeIds!)));
    }

    [Fact]
    public async Task Brief_060_rule_5_without_a_deposit_held_withdrawn_still_records_the_payment_of_what_the_patron_owes()
    {
        var harness = new Harness { Held = 0m, Account = Owing(12.5m) };

        var result = await harness.ExecuteAsync("deposit_withdrawn", 12.5m);

        Assert.Equal(new TerminationResponse(TerminationPayment.Recorded, StoppedAt: null), result.Value);
        Assert.Equal(["account", "deposits", "taken", "pay"], harness.Accounts.Calls);
        Assert.Equal(12.5m, harness.Accounts.WrittenAmount);
    }

    [Theory]
    [InlineData("deposit_withdrawn", null)]
    [InlineData("rules_broken", Explanation)]
    public async Task Brief_060_rule_5_without_a_deposit_held_and_with_nothing_owed_only_the_attribute_is_stored(string reason, string? explanation)
    {
        var harness = new Harness { Held = 0m, Account = Owing(0m) };

        var result = await harness.ExecuteAsync(reason, 0m, explanation: explanation);

        Assert.Equal(new TerminationResponse(TerminationPayment.None, StoppedAt: null), result.Value);
        Assert.Single(harness.Marks.Writes);
        Assert.Equal(0, harness.Accounts.Writes);
    }

    [Fact]
    public async Task Brief_060_rule_5_rules_broken_keeps_the_deposit_with_the_explanation_and_leaves_the_fines_owed()
    {
        var harness = new Harness { Account = Owing(62.5m) };

        var result = await harness.ExecuteAsync("rules_broken", 62.5m, explanation: Explanation);

        Assert.Equal(new TerminationResponse(TerminationPayment.None, StoppedAt: null), result.Value);
        Assert.Equal(["terminate 2026-12-12 RulesBroken [Damaged a book]"], harness.Marks.Writes);
        Assert.Equal(["account", "deposits", "taken", "add charge", "take"], harness.Accounts.Calls);
        Assert.Equal([("DEPOSIT_KEPT", 50m, Explanation)], harness.Accounts.Added);
        Assert.Equal((50m, FakePatronAccountGateway.FirstAddedCharge), (harness.Accounts.Taken!.Value.Amount, Assert.Single(harness.Accounts.Taken.Value.ChargeIds)));
    }

    [Theory]
    [InlineData("add charge", 12.5, TerminationPayment.None, MoneyStep.Deposit)]
    [InlineData("take", 12.5, TerminationPayment.None, MoneyStep.Deposit)]
    [InlineData("take", 62.5, TerminationPayment.NotConfirmed, MoneyStep.Deposit)]
    [InlineData("pay", 62.5, TerminationPayment.NotConfirmed, MoneyStep.Payment)]
    public async Task Part_5_a_failure_after_the_attribute_leaves_the_patron_terminated_names_the_step_writes_nothing_more_and_sends_no_notice(
        string failed,
        double owed,
        TerminationPayment payment,
        MoneyStep stoppedAt)
    {
        var harness = new Harness { Account = Owing((decimal)owed) };
        harness.Accounts.Failures[failed] = KohaFailure.Unavailable();

        var result = await harness.ExecuteAsync("deposit_withdrawn", (decimal)owed);

        Assert.Equal(new TerminationResponse(payment, stoppedAt), result.Value);
        Assert.Single(harness.Marks.Writes);
        Assert.Equal(failed, harness.Accounts.Calls[^1]);
        Assert.Empty(harness.Notices.Actions);
    }

    [Fact]
    public async Task Part_5_a_failed_attribute_is_the_koha_error_and_no_entry_is_recorded()
    {
        var harness = new Harness { Account = Owing(12.5m) };
        harness.Marks.AddFailure = KohaFailure.Unavailable();

        await Assert.ThrowsAsync<KohaFailedException>(() => harness.ExecuteAsync("deposit_withdrawn", 12.5m));

        Assert.Equal(0, harness.Accounts.Writes);
    }

    /// <summary>Settled before any read, because both amounts come from the request.</summary>
    [Theory]
    [InlineData(50, 12.5, 37.51)]
    [InlineData(50, 0, 50.01)]
    [InlineData(50, 50, 0.01)]
    [InlineData(0, 0, 0.01)]
    public async Task Rule_6_a_donated_amount_above_the_deposit_held_minus_the_amount_owed_is_refused_without_a_call_to_koha(
        double held,
        double owed,
        double donated)
    {
        var harness = new Harness { Held = (decimal)held, Account = Owing((decimal)owed) };

        var result = await harness.ExecuteAsync("deposit_donated", (decimal)owed, donated: (decimal)donated);

        AssertError(result, RequestErrorDefinitions.InvalidRequest);
        Assert.Equal(0, harness.Patron.Calls);
        Assert.Empty(harness.Accounts.Calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(-0.01)]
    [InlineData(50.001)]
    public async Task Brief_060_part_3_a_deposit_held_that_is_missing_below_0_or_has_more_than_two_decimals_is_refused_without_a_call_to_koha(
        double? shownHeld)
    {
        var harness = new Harness();

        var result = await harness.ExecuteAsync(new TerminatePatronRequest("42", "deposit_withdrawn", 5m, (decimal?)shownHeld));

        AssertError(result, RequestErrorDefinitions.InvalidRequest);
        Assert.Equal(0, harness.Patron.Calls);
    }

    /// <summary>The amount owed differs as well, so this also shows that the deposit is compared first.</summary>
    [Theory]
    [InlineData(49.99)]
    [InlineData(50.01)]
    public async Task Brief_060_part_3_a_deposit_held_that_differs_from_what_the_dialog_showed_is_refused_without_a_write(double shownHeld)
    {
        var harness = new Harness { Account = Owing(12.5m) };

        var result = await harness.ExecuteAsync(new TerminatePatronRequest("42", "deposit_withdrawn", 12m, (decimal)shownHeld));

        AssertError(result, DepositErrorDefinitions.Changed);
        AssertNothingWritten(harness);
    }

    /// <summary>The patron also has a loan, so these cases also show that the deposit is refused before every other conflict.</summary>
    [Theory]
    [InlineData("DEPOSIT_OUT", false, "deposits.unfinished")]
    [InlineData("DEPOSIT_OUT", true, "deposits.unfinished")]
    [InlineData("DEPOSIT", true, "patrons.terminated")]
    [InlineData("DEPOSIT", false, "deposits.unpaid")]
    public async Task Brief_060_part_3_an_unfinished_deposit_a_termination_and_an_unpaid_deposit_are_refused_in_this_order(
        string owedDebitType,
        bool terminated,
        string code)
    {
        var harness = new Harness
        {
            Held = 0m,
            Termination = terminated ? new PatronTermination(new DateOnly(2026, 11, 1), TerminationReason.RulesBroken) : null,
            Loans = [LoanRecords.Loan(7, "2026-12-01T10:00:00+08:00", "2026-12-15T23:59:00+08:00")],
        };
        harness.Accounts.DepositCharges = [FakePatronAccountGateway.ChargeOf(owedDebitType, 20m, 20m)];

        var result = await harness.ExecuteAsync(new TerminatePatronRequest("42", "deposit_withdrawn", 5m, 0m));

        Assert.Equal(code, result.Error!.Definition.Code);
        AssertNothingWritten(harness);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0.0)]
    [InlineData(0.009)]
    [InlineData(-5.0)]
    [InlineData(10.005)]
    public async Task Rule_6_a_donated_amount_that_is_missing_below_0_01_or_has_more_than_two_decimals_is_refused_without_a_call_to_koha(
        double? donated)
    {
        var harness = new Harness();

        var result = await harness.ExecuteAsync("deposit_donated", 0m, donated: (decimal?)donated);

        AssertError(result, RequestErrorDefinitions.InvalidRequest);
        Assert.Equal(0, harness.Patron.Calls);
    }

    [Fact]
    public async Task Rule_6_the_explanation_is_stored_trimmed_with_every_line_break_replaced_by_a_space()
    {
        var harness = new Harness();

        var result = await harness.ExecuteAsync("rules_broken", 5m, explanation: "  Damaged\r\na book\nand\rleft \n ");

        Assert.True(result.IsSuccess);
        Assert.Equal(["terminate 2026-12-12 RulesBroken [Damaged a book and left]"], harness.Marks.Writes);
    }

    [Fact]
    public async Task Rule_6_an_explanation_of_200_characters_after_trimming_is_stored_whole()
    {
        var harness = new Harness();
        var text = new string('书', 100) + new string('é', 100);

        var result = await harness.ExecuteAsync("rules_broken", 5m, explanation: $"  {text}\n");

        Assert.True(result.IsSuccess);
        Assert.Equal([$"terminate 2026-12-12 RulesBroken [{text}]"], harness.Marks.Writes);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \r\n ")]
    [InlineData("x201")]
    public async Task Rule_6_an_explanation_that_is_missing_empty_or_longer_than_200_characters_after_trimming_is_refused_without_a_call_to_koha(
        string? explanation)
    {
        var harness = new Harness();

        var result = await harness.ExecuteAsync("rules_broken", 5m, explanation: explanation == "x201" ? new string('x', 201) : explanation);

        AssertError(result, RequestErrorDefinitions.InvalidRequest);
        Assert.Equal(0, harness.Patron.Calls);
    }

    [Theory]
    [InlineData("deposit_withdrawn", 10.0, null)]
    [InlineData("deposit_withdrawn", null, "Damaged a book")]
    [InlineData("deposit_withdrawn", null, "")]
    [InlineData("deposit_donated", 10.0, "Damaged a book")]
    [InlineData("rules_broken", 10.0, "Damaged a book")]
    public async Task Rule_6_a_donated_amount_or_an_explanation_given_for_another_reason_is_refused_without_a_call_to_koha(
        string reason,
        double? donated,
        string? explanation)
    {
        var harness = new Harness();

        var result = await harness.ExecuteAsync(reason, 0m, (decimal?)donated, explanation);

        AssertError(result, RequestErrorDefinitions.InvalidRequest);
        Assert.Equal(0, harness.Patron.Calls);
    }

    [Fact]
    public async Task A_patron_who_is_already_terminated_is_refused_without_a_write()
    {
        var harness = new Harness { Held = 0m, Termination = new PatronTermination(new DateOnly(2026, 11, 1), TerminationReason.RulesBroken) };

        var result = await harness.ExecuteAsync("rules_broken", 5m, explanation: Explanation);

        AssertError(result, PatronErrorDefinitions.Terminated);
        AssertNothingWritten(harness);
    }

    [Fact]
    public async Task Rule_6_a_patron_with_a_loan_is_refused_without_a_write()
    {
        var harness = new Harness { Loans = [LoanRecords.Loan(7, "2026-12-01T10:00:00+08:00", "2026-12-15T23:59:00+08:00")] };

        var result = await harness.ExecuteAsync("rules_broken", 5m, explanation: Explanation);

        AssertError(result, PatronErrorDefinitions.LoansOrReservations);
        AssertNothingWritten(harness);
    }

    [Fact]
    public async Task Rule_6_a_patron_with_a_reservation_is_refused_without_a_write()
    {
        var harness = new Harness { Reservations = [ReservationRecords.Reservation(3)] };

        var result = await harness.ExecuteAsync("deposit_withdrawn", 5m);

        AssertError(result, PatronErrorDefinitions.LoansOrReservations);
        AssertNothingWritten(harness);
    }

    [Fact]
    public async Task A_failed_read_of_the_loans_is_the_koha_error_without_a_write()
    {
        var harness = new Harness { LoansFailure = KohaFailure.Unavailable() };

        await Assert.ThrowsAsync<KohaFailedException>(() => harness.ExecuteAsync("deposit_withdrawn", 5m));

        AssertNothingWritten(harness);
    }

    [Theory]
    [InlineData("deposit_withdrawn")]
    [InlineData("rules_broken")]
    public async Task Unapplied_credit_is_refused_with_its_amount_without_a_write(string reason)
    {
        var harness = new Harness { Account = FakePatronAccountGateway.AccountOf(12.5m, 2m) };

        var result = await harness.ExecuteAsync(reason, 12.5m, explanation: reason == "rules_broken" ? Explanation : null);

        AssertError(result, FineErrorDefinitions.UnappliedCredit);
        Assert.Equal("2.00", result.Error!.Metadata["amount"]);
        AssertNothingWritten(harness);
    }

    [Theory]
    [InlineData(12.5, 12.49)]
    [InlineData(12.5, 12.51)]
    [InlineData(0, 0.01)]
    [InlineData(5.004, 5.01)]
    public async Task Decision_7_an_amount_owed_that_differs_by_a_cent_from_what_the_dialog_showed_is_refused_without_a_write(
        double owed,
        double shown)
    {
        var harness = new Harness { Account = FakePatronAccountGateway.AccountOf((decimal)owed, 0m) };

        var result = await harness.ExecuteAsync("deposit_withdrawn", (decimal)shown);

        AssertError(result, PatronErrorDefinitions.OwedChanged);
        AssertNothingWritten(harness);
    }

    [Fact]
    public async Task Decision_7_the_amount_owed_is_compared_in_cents_and_the_payment_is_the_rounded_amount()
    {
        var harness = new Harness { Held = 0m, Account = Owing(5.004m) };

        var result = await harness.ExecuteAsync("deposit_withdrawn", 5m);

        Assert.Equal(TerminationPayment.Recorded, result.Value!.Payment);
        Assert.Equal(5m, harness.Accounts.WrittenAmount);
    }

    [Theory]
    [InlineData("withdrawn", 0.0)]
    [InlineData(null, 0.0)]
    [InlineData("rules_broken", -1.0)]
    [InlineData("rules_broken", 1.005)]
    [InlineData("rules_broken", null)]
    public async Task An_invalid_body_is_refused_without_a_call_to_koha(string? reason, double? owed)
    {
        var harness = new Harness();

        var result = await harness.ExecuteAsync(reason, (decimal?)owed, explanation: reason == "rules_broken" ? Explanation : null);

        AssertError(result, RequestErrorDefinitions.InvalidRequest);
        Assert.Equal(0, harness.Patron.Calls);
        Assert.Empty(harness.Accounts.Calls);
    }

    [Fact]
    public async Task An_invalid_patron_number_is_refused_without_a_call_to_koha()
    {
        var harness = new Harness();

        var result = await harness.ExecuteAsync("rules_broken", 0m, explanation: Explanation, patronId: "0");

        AssertError(result, PatronErrorDefinitions.InvalidIdentifier);
        Assert.Equal(0, harness.Patron.Calls);
    }

    [Fact]
    public async Task A_staff_patron_is_not_found_and_nothing_is_written()
    {
        var harness = new Harness { Category = "S" };

        var result = await harness.ExecuteAsync("rules_broken", 0m, explanation: Explanation);

        AssertError(result, PatronErrorDefinitions.NotFound);
        Assert.Equal("42", result.Error!.Metadata["id"]);
        AssertNothingWritten(harness);
    }

    [Fact]
    public async Task A_failed_read_of_the_account_is_the_koha_error_without_a_write()
    {
        var harness = new Harness();
        harness.Accounts.Failures["account"] = KohaFailure.Unavailable();

        await Assert.ThrowsAsync<KohaFailedException>(() => harness.ExecuteAsync("rules_broken", 0m, explanation: Explanation));

        AssertNothingWritten(harness);
    }

    private static void AssertError(ApplicationResult<TerminationResponse> result, ApplicationErrorDefinition expected)
    {
        Assert.False(result.IsSuccess);
        Assert.Same(expected, result.Error!.Definition);
    }

    [Theory]
    [InlineData("deposit_withdrawn", 12.5, null, TerminationReason.DepositWithdrawn)]
    [InlineData("deposit_donated", 12.5, 20.0, TerminationReason.DepositDonated)]
    [InlineData("rules_broken", 12.5, null, TerminationReason.RulesBroken)]
    public async Task Brief_038_step_13_a_finished_termination_is_announced_with_the_deposit_the_amount_owed_and_the_donation(
        string reason,
        double owed,
        double? donated,
        TerminationReason expected)
    {
        // The type's deposit is 50, but the patron holds 40 (brief 060, rule 10).
        var harness = new Harness { Held = 40m, Account = Owing((decimal)owed) };

        var result = await harness.ExecuteAsync(
            reason, (decimal)owed, (decimal?)donated, reason == "rules_broken" ? Explanation : null);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            new PatronNotice.MembershipEnded(PatronId.TryCreate(42, out var patronId) ? patronId : throw new InvalidOperationException(), "1043", expected, 40m, (decimal)owed, (decimal?)donated),
            Assert.Single(Assert.Single(harness.Notices.Actions)));
    }

    /// <summary>One charge, the fine <see cref="Fine"/>, of what the patron owes.</summary>
    private static PatronAccount Owing(decimal owed) =>
        FakePatronAccountGateway.AccountOf(owed, 0m, owedCharges: owed == 0m ? [] : [new OwedCharge(Fine, "OVERDUE", owed, null, null)]);

    private static void AssertNothingWritten(Harness harness)
    {
        Assert.Empty(harness.Marks.Writes);
        Assert.Equal(0, harness.Accounts.Writes);
    }

    private sealed class Harness
    {
        public PatronAccount? Account
        {
            get; init;
        }

        public PatronTermination? Termination
        {
            get; init;
        }

        public string Category { get; init; } = "M3";

        /// <summary>The deposit held, 50 unless the test sets it.</summary>
        public decimal Held { get; init; } = 50m;

        public IReadOnlyList<CurrentLoan>? Loans { get; init; } = [];

        public KohaFailedException? LoansFailure
        {
            get; init;
        }

        public IReadOnlyList<StoredReservation>? Reservations { get; init; } = [];

        public FakePatronAccountGateway Accounts { get; } = new();

        public FakePatronMarkGateway Marks { get; } = new();

        public RecordingPatronNoticeGateway Notices { get; } = new();

        public FakeGetPatronGateway Patron { get; private set; } = null!;

        public Task<ApplicationResult<TerminationResponse>> ExecuteAsync(
            string? reason,
            decimal? owed,
            decimal? donated = null,
            string? explanation = null,
            string patronId = "42") =>
            ExecuteAsync(new TerminatePatronRequest(patronId, reason, owed, Held, donated, explanation));

        /// <summary>Sends <paramref name="request"/> for a patron with the deposit held <see cref="Held"/>, unless the test sets the deposit charges.</summary>
        public Task<ApplicationResult<TerminationResponse>> ExecuteAsync(TerminatePatronRequest request)
        {
            if (Accounts.DepositCharges.Count == 0)
            {
                Accounts.HoldDeposit(Held);
            }

            if (Account is not null)
            {
                Accounts.Account = Account;
            }

            Patron = new FakeGetPatronGateway(new GetPatronResponse(
                "42", "1043", "Mei Ling", "Tan", null, "2026-12-04", "2027-12-04", Category, PatronGender.Female,
                null, null, null, null, null, null, null, null, null, null, Expired: false, Termination: Termination));
            var categories = new FakeListPatronCategoriesGateway(
                new PatronCategory("M3", "Member", 0m, IsStaff: false, Deposit: 50),
                new PatronCategory("S", "Staff", 0m, IsStaff: true));
            var useCase = new TerminatePatronUseCase(
                new FinesPatronReader(Patron, categories),
                new FakeListPatronLoansGateway(Loans) { Failure = LoansFailure },
                new FakeListPatronReservationsGateway(Reservations),
                Accounts,
                new DepositReader(Accounts),
                new DepositWithdrawal(Accounts),
                Marks,
                Notices,
                LibraryCalendars.On());
            return useCase.ExecuteAsync(request, TestContext.Current.CancellationToken);
        }
    }
}
