using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Outcomes;
using Minioasis.Application.Fines.Results;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Fines.TestDoubles;
using Minioasis.Application.Tests.Loans.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Minioasis.Application.Tests.Reservations.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Patrons.UseCases;

/// <summary><c>terminatePatron</c> (brief 030, rules 6 and 7, decision 7, and part 5).</summary>
public sealed class TerminatePatronUseCaseTests
{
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

        var result = await harness.ExecuteAsync("rules_broken", 12.5m);

        Assert.Equal(new TerminationResponse(TerminationPayment.None, PaymentFailed: false), result.Value);
        Assert.Equal(["terminate 2026-12-12 RulesBroken"], harness.Marks.Writes);
        Assert.Equal(["account"], harness.Accounts.Calls);
    }

    [Fact]
    public async Task Part_5_a_failed_payment_leaves_the_patron_terminated_and_says_that_the_payment_is_not_confirmed()
    {
        var harness = new Harness { Account = FakePatronAccountGateway.AccountOf(12.5m, 0m) };
        harness.Accounts.WriteOutcome = FinesGatewayOutcome.Unavailable;

        var result = await harness.ExecuteAsync("deposit_withdrawn", 12.5m);

        Assert.Equal(new TerminationResponse(TerminationPayment.NotConfirmed, PaymentFailed: true), result.Value);
        Assert.Equal(["terminate 2026-12-12 DepositWithdrawn"], harness.Marks.Writes);
    }

    [Fact]
    public async Task Part_5_a_failed_attribute_is_the_koha_error_and_no_payment_is_recorded()
    {
        var harness = new Harness { Account = FakePatronAccountGateway.AccountOf(12.5m, 0m) };
        harness.Marks.AddOutcome = PatronMarkOutcome.Unavailable;

        var result = await harness.ExecuteAsync("deposit_withdrawn", 12.5m);

        AssertError(result, KohaErrorDefinitions.Unavailable);
        Assert.Equal(["account"], harness.Accounts.Calls);
    }

    [Fact]
    public async Task A_patron_who_is_already_terminated_is_refused_without_a_write()
    {
        var harness = new Harness { Termination = new PatronTermination(new DateOnly(2026, 11, 1), TerminationReason.RulesBroken) };

        var result = await harness.ExecuteAsync("rules_broken", 5m);

        AssertError(result, PatronErrorDefinitions.Terminated);
        AssertNothingWritten(harness);
    }

    [Fact]
    public async Task Rule_6_a_patron_with_a_loan_is_refused_before_the_account_is_read()
    {
        var harness = new Harness { Loans = ListPatronLoansGatewayResult.Listed([LoanRecords.Loan(7, "2026-12-01T10:00:00+08:00", "2026-12-15T23:59:00+08:00")]) };

        var result = await harness.ExecuteAsync("rules_broken", 5m);

        AssertError(result, PatronErrorDefinitions.LoansOrReservations);
        Assert.Empty(harness.Accounts.Calls);
        AssertNothingWritten(harness);
    }

    [Fact]
    public async Task Rule_6_a_patron_with_a_reservation_is_refused_without_a_write()
    {
        var harness = new Harness { Reservations = ListPatronReservationsGatewayResult.Listed([ReservationRecords.Reservation(3)]) };

        var result = await harness.ExecuteAsync("deposit_withdrawn", 5m);

        AssertError(result, PatronErrorDefinitions.LoansOrReservations);
        AssertNothingWritten(harness);
    }

    [Fact]
    public async Task A_failed_read_of_the_loans_is_the_koha_error_without_a_write()
    {
        var harness = new Harness { Loans = ListPatronLoansGatewayResult.Failed(ListPatronLoansOutcome.Unavailable) };

        var result = await harness.ExecuteAsync("deposit_withdrawn", 5m);

        AssertError(result, KohaErrorDefinitions.Unavailable);
        AssertNothingWritten(harness);
    }

    [Theory]
    [InlineData("deposit_withdrawn")]
    [InlineData("rules_broken")]
    public async Task Unapplied_credit_is_refused_with_its_amount_without_a_write(string reason)
    {
        var harness = new Harness { Account = FakePatronAccountGateway.AccountOf(12.5m, 2m) };

        var result = await harness.ExecuteAsync(reason, 12.5m);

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

        var result = await harness.ExecuteAsync(reason, (decimal?)owed);

        AssertError(result, PatronErrorDefinitions.InvalidRequest);
        Assert.Equal(0, harness.Patron.Calls);
        Assert.Empty(harness.Accounts.Calls);
    }

    [Fact]
    public async Task An_invalid_patron_number_is_refused_without_a_call_to_koha()
    {
        var harness = new Harness();

        var result = await harness.ExecuteAsync("rules_broken", 0m, patronId: "0");

        AssertError(result, PatronErrorDefinitions.InvalidIdentifier);
        Assert.Equal(0, harness.Patron.Calls);
    }

    [Fact]
    public async Task A_staff_patron_is_not_found_and_nothing_is_written()
    {
        var harness = new Harness { Category = "S" };

        var result = await harness.ExecuteAsync("rules_broken", 0m);

        AssertError(result, PatronErrorDefinitions.NotFound);
        Assert.Equal("42", result.Error!.Metadata["id"]);
        AssertNothingWritten(harness);
    }

    [Fact]
    public async Task A_failed_read_of_the_account_is_the_koha_error_without_a_write()
    {
        var harness = new Harness();
        harness.Accounts.Account = FinesGatewayResult<PatronAccount>.Failed(FinesGatewayOutcome.Unavailable);

        var result = await harness.ExecuteAsync("rules_broken", 0m);

        AssertError(result, KohaErrorDefinitions.Unavailable);
        AssertNothingWritten(harness);
    }

    private static void AssertError(ApplicationResult<TerminationResponse> result, ApplicationErrorDefinition expected)
    {
        Assert.False(result.IsSuccess);
        Assert.Same(expected, result.Error!.Definition);
        Assert.Equal(PatronOperationNames.Terminate, result.Error.Operation);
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

        public ListPatronLoansGatewayResult Loans { get; init; } = ListPatronLoansGatewayResult.Listed([]);

        public ListPatronReservationsGatewayResult Reservations { get; init; } = ListPatronReservationsGatewayResult.Listed([]);

        public FakePatronAccountGateway Accounts { get; } = new();

        public FakePatronMarkGateway Marks { get; } = new();

        public FakeGetPatronGateway Patron { get; private set; } = null!;

        public Task<ApplicationResult<TerminationResponse>> ExecuteAsync(string? reason, decimal? owed, string patronId = "42")
        {
            if (Account is not null)
            {
                Accounts.Account = FinesGatewayResult<PatronAccount>.Read(Account);
            }

            Patron = new FakeGetPatronGateway(GetPatronGatewayResult.Found(new GetPatronResponse(
                "42", "1043", "Mei Ling", "Tan", null, "2026-12-04", "2027-12-04", Category, PatronGender.Female,
                null, null, null, null, null, null, null, null, null, null, Expired: false, Termination: Termination)));
            var useCase = new TerminatePatronUseCase(
                new FinesPatronReader(Patron, FinesPatrons.Categories()),
                new FakeListPatronLoansGateway(Loans),
                new FakeListPatronReservationsGateway(Reservations),
                Accounts,
                Marks,
                LibraryCalendars.On());
            return useCase.ExecuteAsync(new TerminatePatronRequest(patronId, reason, owed), TestContext.Current.CancellationToken);
        }
    }
}
