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

    [Fact]
    public async Task Rule_7_deposit_withdrawn_stores_the_attribute_first_and_then_one_payment_of_the_whole_amount_owed()
    {
        var harness = new Harness { Account = FakePatronAccountGateway.AccountOf(12.5m, 0m) };

        var result = await harness.ExecuteAsync("deposit_withdrawn", 12.5m);

        Assert.Equal(new TerminationResponse(TerminationPayment.Recorded, PaymentFailed: false), result.Value);
        Assert.Equal(["terminate 2026-12-12 DepositWithdrawn"], harness.Marks.Writes);
        Assert.Equal(["account", "pay"], harness.Accounts.Calls);
        Assert.Equal(12.5m, harness.Accounts.WrittenAmount);
    }

    [Fact]
    public async Task Rule_7_deposit_withdrawn_with_nothing_owed_records_no_payment()
    {
        var harness = new Harness { Account = FakePatronAccountGateway.AccountOf(0m, 0m) };

        var result = await harness.ExecuteAsync("deposit_withdrawn", 0m);

        Assert.Equal(new TerminationResponse(TerminationPayment.None, PaymentFailed: false), result.Value);
        Assert.Equal(["terminate 2026-12-12 DepositWithdrawn"], harness.Marks.Writes);
        Assert.Equal(["account"], harness.Accounts.Calls);
    }

    [Fact]
    public async Task Rule_6_rules_broken_stores_the_attribute_and_records_no_payment_even_when_the_patron_owes()
    {
        var harness = new Harness { Account = FakePatronAccountGateway.AccountOf(12.5m, 0m) };

        var result = await harness.ExecuteAsync("rules_broken", 12.5m, explanation: Explanation);

        Assert.Equal(new TerminationResponse(TerminationPayment.None, PaymentFailed: false), result.Value);
        Assert.Equal(["terminate 2026-12-12 RulesBroken [Damaged a book]"], harness.Marks.Writes);
        Assert.Equal(["account"], harness.Accounts.Calls);
    }

    [Fact]
    public async Task Part_5_a_failed_payment_leaves_the_patron_terminated_and_says_that_the_payment_is_not_confirmed()
    {
        var harness = new Harness { Account = FakePatronAccountGateway.AccountOf(12.5m, 0m) };
        harness.Accounts.FailWrites(KohaFailure.Unavailable());

        var result = await harness.ExecuteAsync("deposit_withdrawn", 12.5m);

        Assert.Equal(new TerminationResponse(TerminationPayment.NotConfirmed, PaymentFailed: true), result.Value);
        Assert.Equal(["terminate 2026-12-12 DepositWithdrawn"], harness.Marks.Writes);
    }

    [Fact]
    public async Task Part_5_a_failed_attribute_is_the_koha_error_and_no_payment_is_recorded()
    {
        var harness = new Harness { Account = FakePatronAccountGateway.AccountOf(12.5m, 0m) };
        harness.Marks.AddFailure = KohaFailure.Unavailable();

        await Assert.ThrowsAsync<KohaFailedException>(() => harness.ExecuteAsync("deposit_withdrawn", 12.5m));

        Assert.Equal(["account"], harness.Accounts.Calls);
    }

    [Fact]
    public async Task Rule_6_deposit_donated_stores_the_amount_first_and_then_one_payment_of_the_whole_amount_owed()
    {
        var harness = new Harness { Account = FakePatronAccountGateway.AccountOf(12.5m, 0m) };

        // 37.50 is the whole deposit minus the amount owed, the highest amount allowed.
        var result = await harness.ExecuteAsync("deposit_donated", 12.5m, donated: 37.5m);

        Assert.Equal(new TerminationResponse(TerminationPayment.Recorded, PaymentFailed: false), result.Value);
        Assert.Equal(["terminate 2026-12-12 DepositDonated [37.5]"], harness.Marks.Writes);
        Assert.Equal(["account", "pay"], harness.Accounts.Calls);
        Assert.Equal(12.5m, harness.Accounts.WrittenAmount);
    }

    [Fact]
    public async Task Rule_6_deposit_donated_with_nothing_owed_records_no_payment()
    {
        var harness = new Harness { Account = FakePatronAccountGateway.AccountOf(0m, 0m) };

        var result = await harness.ExecuteAsync("deposit_donated", 0m, donated: 0.01m);

        Assert.Equal(new TerminationResponse(TerminationPayment.None, PaymentFailed: false), result.Value);
        Assert.Equal(["terminate 2026-12-12 DepositDonated [0.01]"], harness.Marks.Writes);
        Assert.Equal(["account"], harness.Accounts.Calls);
    }

    [Fact]
    public async Task Part_5_a_failed_payment_after_a_donation_leaves_the_patron_terminated()
    {
        var harness = new Harness { Account = FakePatronAccountGateway.AccountOf(12.5m, 0m) };
        harness.Accounts.FailWrites(KohaFailure.Unavailable());

        var result = await harness.ExecuteAsync("deposit_donated", 12.5m, donated: 10m);

        Assert.Equal(new TerminationResponse(TerminationPayment.NotConfirmed, PaymentFailed: true), result.Value);
        Assert.Equal(["terminate 2026-12-12 DepositDonated [10]"], harness.Marks.Writes);
    }

    [Theory]
    [InlineData(50, 12.5, 37.51)]
    [InlineData(50, 0, 50.01)]
    [InlineData(50, 50, 0.01)]
    [InlineData(null, 0, 0.01)]
    public async Task Rule_6_a_donated_amount_above_the_deposit_minus_the_amount_owed_is_refused_without_a_write(
        int? deposit,
        double owed,
        double donated)
    {
        var harness = new Harness { Deposit = deposit, Account = FakePatronAccountGateway.AccountOf((decimal)owed, 0m) };

        var result = await harness.ExecuteAsync("deposit_donated", (decimal)owed, donated: (decimal)donated);

        AssertError(result, RequestErrorDefinitions.InvalidRequest);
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
        var harness = new Harness { Termination = new PatronTermination(new DateOnly(2026, 11, 1), TerminationReason.RulesBroken) };

        var result = await harness.ExecuteAsync("rules_broken", 5m, explanation: Explanation);

        AssertError(result, PatronErrorDefinitions.Terminated);
        AssertNothingWritten(harness);
    }

    [Fact]
    public async Task Rule_6_a_patron_with_a_loan_is_refused_before_the_account_is_read()
    {
        var harness = new Harness { Loans = [LoanRecords.Loan(7, "2026-12-01T10:00:00+08:00", "2026-12-15T23:59:00+08:00")] };

        var result = await harness.ExecuteAsync("rules_broken", 5m, explanation: Explanation);

        AssertError(result, PatronErrorDefinitions.LoansOrReservations);
        Assert.Empty(harness.Accounts.Calls);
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
        var harness = new Harness { Account = FakePatronAccountGateway.AccountOf(5.004m, 0m) };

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
        var harness = new Harness { Account = FakePatronAccountGateway.AccountOf((decimal)owed, 0m) };

        var result = await harness.ExecuteAsync(
            reason, (decimal)owed, (decimal?)donated, reason == "rules_broken" ? Explanation : null);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            new PatronNotice.MembershipEnded(PatronId.TryCreate(42, out var patronId) ? patronId : throw new InvalidOperationException(), "1043", expected, 50m, (decimal)owed, (decimal?)donated),
            Assert.Single(Assert.Single(harness.Notices.Actions)));
    }

    [Fact]
    public async Task Brief_038_step_13_a_termination_whose_payment_failed_sends_no_notice()
    {
        var harness = new Harness { Account = FakePatronAccountGateway.AccountOf(12.5m, 0m) };
        harness.Accounts.Failures["pay"] = KohaFailure.Unavailable();

        await harness.ExecuteAsync("deposit_withdrawn", 12.5m);

        Assert.Empty(harness.Notices.Actions);
    }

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

        /// <summary>The deposit of the patron type M3, 50 unless the test sets it.</summary>
        public int? Deposit { get; init; } = 50;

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
            string patronId = "42")
        {
            if (Account is not null)
            {
                Accounts.Account = Account;
            }

            Patron = new FakeGetPatronGateway(new GetPatronResponse(
                "42", "1043", "Mei Ling", "Tan", null, "2026-12-04", "2027-12-04", Category, PatronGender.Female,
                null, null, null, null, null, null, null, null, null, null, Expired: false, Termination: Termination));
            var categories = new FakeListPatronCategoriesGateway(
                new PatronCategory("M3", "Member", 0m, IsStaff: false, Deposit: Deposit),
                new PatronCategory("S", "Staff", 0m, IsStaff: true));
            var useCase = new TerminatePatronUseCase(
                new FinesPatronReader(Patron, categories),
                new FakeListPatronLoansGateway(Loans) { Failure = LoansFailure },
                new FakeListPatronReservationsGateway(Reservations),
                Accounts,
                Marks,
                Notices,
                LibraryCalendars.On());
            return useCase.ExecuteAsync(
                new TerminatePatronRequest(patronId, reason, owed, donated, explanation),
                TestContext.Current.CancellationToken);
        }
    }
}
