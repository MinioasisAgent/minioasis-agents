using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Outcomes;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Results;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Memberships.Outcomes;
using Minioasis.Application.Memberships.Results;
using Minioasis.Application.Memberships.UseCases;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Tests.Fines.TestDoubles;
using Minioasis.Application.Tests.Loans.TestDoubles;
using Minioasis.Application.Tests.Memberships.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Patrons.UseCases;

public sealed class GetPatronUseCaseTests
{
    private static readonly GetPatronResponse Record = new(
        "42", "1043", "Mei Ling", "Tan", null, "2026-12-04", "2027-12-04", "M3", PatronGender.Female,
        "900101011234", "012", null, null, null, null, null, null, null, null, Expired: false);

    [Fact]
    public async Task Behavior_21_returns_the_record_that_the_gateway_found()
    {
        var gateway = new FakeGetPatronGateway(GetPatronGatewayResult.Found(Record));

        var result = await UseCase(gateway).ExecuteAsync(new GetPatronRequest("42"), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(Record, result.Value! with
        {
            Status = null
        });
        Assert.Equal(42, gateway.LastPatronId!.Value);
    }

    public static TheoryData<decimal, int?, bool, PatronState, SuspensionReason?, decimal> Statuses => new()
    {
        { 49.99m, 50, false, PatronState.Active, null, 49.99m },
        { 50m, 50, false, PatronState.Suspended, SuspensionReason.Owes, 50m },
        { 50.004m, 50, false, PatronState.Suspended, SuspensionReason.Owes, 50m },
        { 0.01m, null, false, PatronState.Suspended, SuspensionReason.Owes, 0.01m },
        { 0m, null, false, PatronState.Active, null, 0m },
        { -3m, 0, false, PatronState.Active, null, 0m },
        { 0m, 50, true, PatronState.Suspended, SuspensionReason.Expired, 0m },
        { 80m, 50, true, PatronState.Suspended, SuspensionReason.Expired, 80m },
    };

    [Theory]
    [MemberData(nameof(Statuses))]
    public async Task Rule_030_2_the_status_comes_from_the_expiration_the_balance_and_the_deposit_of_the_type(
        decimal balance,
        int? deposit,
        bool expired,
        PatronState state,
        SuspensionReason? reason,
        decimal owed)
    {
        var gateway = new FakeGetPatronGateway(GetPatronGatewayResult.Found(Record with
        {
            Expired = expired
        }));

        var result = await UseCase(gateway, standing: PatronStandings.Of(balance, deposit)).ExecuteAsync(
            new GetPatronRequest("42"),
            TestContext.Current.CancellationToken);

        Assert.Equal(new PatronStatus(state, reason, owed, deposit ?? 0, 0m, null, null), result.Value!.Status);
    }

    [Fact]
    public async Task Rule_030_2_the_status_uses_the_balance_in_koha_not_the_charges_owed()
    {
        var gateway = new FakeGetPatronGateway(GetPatronGatewayResult.Found(Record));
        var accounts = new FakePatronAccountGateway();
        var standing = PatronStandings.Of(deposit: 50, accounts: accounts);
        accounts.Account = FinesGatewayResult<PatronAccount>.Read(FakePatronAccountGateway.AccountOf(60m, 20m));

        var result = await UseCase(gateway, standing: standing).ExecuteAsync(new GetPatronRequest("42"), TestContext.Current.CancellationToken);

        Assert.Equal(new PatronStatus(PatronState.Active, null, 40m, 50, 0m, null, null), result.Value!.Status);
    }

    [Fact]
    public async Task Rule_030_2_a_terminated_patron_is_terminated_whatever_the_expiration_and_the_balance()
    {
        var terminated = Record with
        {
            Expired = true,
            Termination = new PatronTermination(new DateOnly(2027, 2, 1), TerminationReason.RulesBroken)
        };
        var gateway = new FakeGetPatronGateway(GetPatronGatewayResult.Found(terminated));

        var result = await UseCase(gateway, standing: PatronStandings.Of(80m)).ExecuteAsync(
            new GetPatronRequest("42"),
            TestContext.Current.CancellationToken);

        Assert.Equal(
            new PatronStatus(PatronState.Terminated, null, 80m, 50m, 0m, new DateOnly(2027, 2, 1), TerminationReason.RulesBroken),
            result.Value!.Status);
    }

    [Fact]
    public async Task Rule_030_2_when_the_balance_cannot_be_read_nothing_is_returned_in_part()
    {
        var gateway = new FakeGetPatronGateway(GetPatronGatewayResult.Found(Record));
        var accounts = new FakePatronAccountGateway();
        var standing = PatronStandings.Of(accounts: accounts);
        accounts.Account = FinesGatewayResult<PatronAccount>.Failed(FinesGatewayOutcome.Unavailable);

        var result = await UseCase(gateway, standing: standing).ExecuteAsync(new GetPatronRequest("42"), TestContext.Current.CancellationToken);

        Assert.Same(KohaErrorDefinitions.Unavailable, result.Error!.Definition);
    }

    /// <summary>
    /// A loan due on 2 December is 10 days late on 12 December: 5.00 at 0.50 a day. The deposit is 50, or none.
    /// </summary>
    public static TheoryData<string, decimal, int?, bool, PatronState, SuspensionReason?, decimal> LateBookStatuses => new()
    {
        { "only the sum reaches", 45m, 50, false, PatronState.Suspended, SuspensionReason.LateBooks, 5m },
        { "the sum stays below", 44.99m, 50, false, PatronState.Active, null, 5m },
        { "owes wins over late books", 50m, 50, false, PatronState.Suspended, SuspensionReason.Owes, 5m },
        { "expired wins over late books", 45m, 50, true, PatronState.Suspended, SuspensionReason.Expired, 5m },
        { "no deposit and a fine so far", 0m, null, false, PatronState.Suspended, SuspensionReason.LateBooks, 5m },
        { "a credit is not owed", -10m, 10, false, PatronState.Active, null, 5m },
    };

    [Theory]
    [MemberData(nameof(LateBookStatuses))]
    public async Task Rule_036_2_the_fine_so_far_of_late_books_counts_towards_the_deposit_after_expired_and_owes(
        string name,
        decimal balance,
        int? deposit,
        bool expired,
        PatronState state,
        SuspensionReason? reason,
        decimal late)
    {
        var gateway = new FakeGetPatronGateway(GetPatronGatewayResult.Found(Record with
        {
            Expired = expired
        }));
        var standing = PatronStandings.Of(balance, deposit, lateFines: LateFinesReaders.WithLoans(null, LateFinesReaders.LoanDue("2026-12-02")));

        var result = await UseCase(gateway, standing: standing).ExecuteAsync(new GetPatronRequest("42"), TestContext.Current.CancellationToken);

        var status = result.Value!.Status!;
        Assert.True((state, reason, late) == (status.State, status.SuspendedBecause, status.LateFinesSoFar), name);
    }

    [Fact]
    public async Task Rule_036_1_the_fine_so_far_is_the_late_books_total_of_get_patron_fines_with_the_limit_of_the_copys_price()
    {
        // 10 days late, 5.00 limited to the price 2.00; 4 days late, 2.00; due today, not late.
        CurrentLoan[] loans =
        [
            LateFinesReaders.LoanDue("2026-12-02", itemId: 1, price: 2m),
            LateFinesReaders.LoanDue("2026-12-08", itemId: 2, price: 30m),
            LateFinesReaders.LoanDue("2026-12-12", itemId: 3),
        ];
        var estimates = new FakeFineEstimateGateway
        {
            Rules = FinesGatewayResult<OverdueFineRules>.Read(new OverdueFineRules(0.5m, 0, 1, false, 0m, CapToPrice: true)),
        };
        var standing = PatronStandings.Of(10m, 50, lateFines: LateFinesReaders.WithLoans(estimates, loans));

        var result = await UseCase(new FakeGetPatronGateway(GetPatronGatewayResult.Found(Record)), standing: standing)
            .ExecuteAsync(new GetPatronRequest("42"), TestContext.Current.CancellationToken);
        var fines = await new GetPatronFinesUseCase(
                new FinesPatronReader(FinesPatrons.Patron(), FinesPatrons.Categories()),
                new FakePatronAccountGateway(),
                new FakeListPatronLoansGateway(ListPatronLoansGatewayResult.Listed(loans)),
                new LateLoanEstimator(estimates),
                new FixedTimeProvider(LateFinesReaders.Now))
            .ExecuteAsync(new GetPatronFinesRequest("42"), TestContext.Current.CancellationToken);

        Assert.Equal(4m, result.Value!.Status!.LateFinesSoFar);
        Assert.Equal(fines.Value!.LateBooksEstimate, result.Value.Status.LateFinesSoFar);
        Assert.Equal("M3", estimates.LastCategoryCode);
    }

    [Fact]
    public async Task Rule_036_1_reads_no_fine_rule_when_no_loan_is_late()
    {
        var estimates = new FakeFineEstimateGateway();
        var standing = PatronStandings.Of(lateFines: LateFinesReaders.WithLoans(estimates, LateFinesReaders.LoanDue("2026-12-12")));

        var result = await UseCase(new FakeGetPatronGateway(GetPatronGatewayResult.Found(Record)), standing: standing)
            .ExecuteAsync(new GetPatronRequest("42"), TestContext.Current.CancellationToken);

        Assert.Equal(0m, result.Value!.Status!.LateFinesSoFar);
        Assert.Equal(0, estimates.Calls);
    }

    [Theory]
    [InlineData(ListPatronLoansOutcome.Unavailable, "koha.unavailable")]
    [InlineData(ListPatronLoansOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListPatronLoansOutcome.InvalidResponse, "koha.invalid_response")]
    public async Task Step_036_6_when_the_loans_cannot_be_read_nothing_is_returned_in_part(ListPatronLoansOutcome outcome, string code)
    {
        var loans = new FakeListPatronLoansGateway(ListPatronLoansGatewayResult.Failed(outcome));
        var standing = PatronStandings.Of(lateFines: LateFinesReaders.Of(loans));

        var result = await UseCase(new FakeGetPatronGateway(GetPatronGatewayResult.Found(Record)), standing: standing)
            .ExecuteAsync(new GetPatronRequest("42"), TestContext.Current.CancellationToken);

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("patrons.get", result.Error.Operation);
    }

    [Fact]
    public async Task Step_036_6_when_a_read_of_the_estimate_fails_for_a_late_loan_nothing_is_returned_in_part()
    {
        var estimates = new FakeFineEstimateGateway { Rules = FinesGatewayResult<OverdueFineRules>.Failed(FinesGatewayOutcome.Unavailable) };
        var standing = PatronStandings.Of(lateFines: LateFinesReaders.WithLoans(estimates, LateFinesReaders.LoanDue("2026-12-02")));

        var result = await UseCase(new FakeGetPatronGateway(GetPatronGatewayResult.Found(Record)), standing: standing)
            .ExecuteAsync(new GetPatronRequest("42"), TestContext.Current.CancellationToken);

        Assert.Same(KohaErrorDefinitions.Unavailable, result.Error!.Definition);
    }

    [Fact]
    public async Task A_patron_that_koha_no_longer_holds_when_its_loans_are_read_is_not_found()
    {
        var loans = new FakeListPatronLoansGateway(ListPatronLoansGatewayResult.Failed(ListPatronLoansOutcome.PatronNotFound));
        var standing = PatronStandings.Of(lateFines: LateFinesReaders.Of(loans));

        var result = await UseCase(new FakeGetPatronGateway(GetPatronGatewayResult.Found(Record)), standing: standing)
            .ExecuteAsync(new GetPatronRequest("42"), TestContext.Current.CancellationToken);

        Assert.Same(PatronErrorDefinitions.NotFound, result.Error!.Definition);
        Assert.Equal("42", result.Error.Metadata["id"]);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("01")]
    [InlineData("1.0")]
    [InlineData("abc")]
    [InlineData("2147483648")]
    [InlineData(null)]
    [InlineData("")]
    public async Task Behavior_24_refuses_an_invalid_id_without_calling_koha(string? id)
    {
        var gateway = new FakeGetPatronGateway(GetPatronGatewayResult.Found(Record));

        var result = await UseCase(gateway).ExecuteAsync(new GetPatronRequest(id), TestContext.Current.CancellationToken);

        Assert.Same(PatronErrorDefinitions.InvalidIdentifier, result.Error!.Definition);
        Assert.Equal("patrons.get", result.Error.Operation);
        Assert.Equal(0, gateway.Calls);
    }

    [Fact]
    public async Task Behavior_23_reports_a_patron_that_koha_does_not_have_as_not_found_with_its_number()
    {
        var gateway = new FakeGetPatronGateway(GetPatronGatewayResult.Failed(GetPatronOutcome.NotFound));

        var result = await UseCase(gateway).ExecuteAsync(new GetPatronRequest("2147483647"), TestContext.Current.CancellationToken);

        Assert.Same(PatronErrorDefinitions.NotFound, result.Error!.Definition);
        Assert.Equal("2147483647", result.Error.Metadata["id"]);
    }

    [Theory]
    [InlineData(GetPatronOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(GetPatronOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(GetPatronOutcome.Unavailable, "koha.unavailable")]
    public async Task Behavior_24_each_failure_of_the_gateway_gives_its_error(GetPatronOutcome outcome, string code)
    {
        var gateway = new FakeGetPatronGateway(GetPatronGatewayResult.Failed(outcome));

        var result = await UseCase(gateway).ExecuteAsync(new GetPatronRequest("42"), TestContext.Current.CancellationToken);

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("patrons.get", result.Error.Operation);
    }

    private static readonly GetPatronResponse Switched = Record with { PatronTypeId = "M5", NextPatronTypeId = null, NextPatronTypeFrom = null };

    [Fact]
    public async Task Rule_029_9_switches_to_a_type_booked_from_today_and_answers_the_record_read_again()
    {
        var booked = Record with
        {
            NextPatronTypeId = "M5",
            NextPatronTypeFrom = LibraryCalendars.Today
        };
        var gateway = new FakeGetPatronGateway(GetPatronGatewayResult.Found(booked), GetPatronGatewayResult.Found(Switched));
        var memberships = Memberships(new StoredBooking(998, "M5", LibraryCalendars.Today));

        var result = await UseCase(gateway, memberships).ExecuteAsync(new GetPatronRequest("42"), TestContext.Current.CancellationToken);

        Assert.Equal(Switched, result.Value! with
        {
            Status = null
        });
        Assert.Equal(["read", "update", "remove"], memberships.Calls);
        Assert.Equal(new MembershipUpdate("M5", null, null), memberships.Updated!.Value.Update);
        Assert.Equal(998, memberships.RemovedBooking);
        Assert.Equal(2, gateway.Calls);
    }

    [Fact]
    public async Task Rule_029_9_switches_to_a_type_booked_from_an_earlier_day()
    {
        var earlier = LibraryCalendars.Today.AddDays(-3);
        var booked = Record with
        {
            NextPatronTypeId = "M5",
            NextPatronTypeFrom = earlier
        };
        var gateway = new FakeGetPatronGateway(GetPatronGatewayResult.Found(booked), GetPatronGatewayResult.Found(Switched));
        var memberships = Memberships(new StoredBooking(998, "M5", earlier));

        var result = await UseCase(gateway, memberships).ExecuteAsync(new GetPatronRequest("42"), TestContext.Current.CancellationToken);

        Assert.Equal(Switched, result.Value! with
        {
            Status = null
        });
        Assert.Equal(["read", "update", "remove"], memberships.Calls);
    }

    [Fact]
    public async Task Rule_029_9_a_type_booked_from_a_later_day_is_shown_and_nothing_is_written()
    {
        var booked = Record with
        {
            NextPatronTypeId = "M5",
            NextPatronTypeFrom = LibraryCalendars.Today.AddDays(1)
        };
        var gateway = new FakeGetPatronGateway(GetPatronGatewayResult.Found(booked));
        var memberships = Memberships(new StoredBooking(998, "M5", LibraryCalendars.Today.AddDays(1)));

        var result = await UseCase(gateway, memberships).ExecuteAsync(new GetPatronRequest("42"), TestContext.Current.CancellationToken);

        Assert.Equal(booked, result.Value! with
        {
            Status = null
        });
        Assert.Empty(memberships.Calls);
    }

    [Fact]
    public async Task Rule_029_9_when_the_new_category_fails_the_booking_is_kept_and_the_record_is_answered_as_koha_holds_it()
    {
        var booked = Record with
        {
            NextPatronTypeId = "M5",
            NextPatronTypeFrom = LibraryCalendars.Today
        };
        var gateway = new FakeGetPatronGateway(GetPatronGatewayResult.Found(booked));
        var memberships = Memberships(new StoredBooking(998, "M5", LibraryCalendars.Today));
        memberships.UpdateOutcome = MembershipGatewayOutcome.Unavailable;

        var result = await UseCase(gateway, memberships).ExecuteAsync(new GetPatronRequest("42"), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(booked, result.Value! with
        {
            Status = null
        });
        Assert.Equal(["read", "update"], memberships.Calls);
    }

    [Fact]
    public async Task Rule_029_9_when_removing_the_booking_fails_the_record_is_still_answered()
    {
        var booked = Record with
        {
            NextPatronTypeId = "M5",
            NextPatronTypeFrom = LibraryCalendars.Today
        };
        var stillBooked = booked with
        {
            PatronTypeId = "M5"
        };
        var gateway = new FakeGetPatronGateway(GetPatronGatewayResult.Found(booked), GetPatronGatewayResult.Found(stillBooked));
        var memberships = Memberships(new StoredBooking(998, "M5", LibraryCalendars.Today));
        memberships.RemoveOutcome = MembershipGatewayOutcome.Unavailable;

        var result = await UseCase(gateway, memberships).ExecuteAsync(new GetPatronRequest("42"), TestContext.Current.CancellationToken);

        Assert.Equal(stillBooked, result.Value! with
        {
            Status = null
        });
        Assert.Equal(["read", "update", "remove"], memberships.Calls);
    }

    [Fact]
    public async Task Rule_029_9_when_the_second_read_fails_the_first_record_is_answered()
    {
        var booked = Record with
        {
            NextPatronTypeId = "M5",
            NextPatronTypeFrom = LibraryCalendars.Today
        };
        var gateway = new FakeGetPatronGateway(GetPatronGatewayResult.Found(booked), GetPatronGatewayResult.Failed(GetPatronOutcome.Unavailable));
        var memberships = Memberships(new StoredBooking(998, "M5", LibraryCalendars.Today));

        var result = await UseCase(gateway, memberships).ExecuteAsync(new GetPatronRequest("42"), TestContext.Current.CancellationToken);

        Assert.Equal(booked, result.Value! with
        {
            Status = null
        });
    }

    [Fact]
    public async Task Rule_029_9_when_the_membership_cannot_be_read_nothing_is_written_and_the_record_is_answered()
    {
        var booked = Record with
        {
            NextPatronTypeId = "M5",
            NextPatronTypeFrom = LibraryCalendars.Today
        };
        var gateway = new FakeGetPatronGateway(GetPatronGatewayResult.Found(booked));
        var memberships = new FakeMembershipGateway { Read = MembershipGatewayResult<StoredMembership>.Failed(MembershipGatewayOutcome.InvalidResponse) };

        var result = await UseCase(gateway, memberships).ExecuteAsync(new GetPatronRequest("42"), TestContext.Current.CancellationToken);

        Assert.Equal(booked, result.Value! with
        {
            Status = null
        });
        Assert.Equal(["read"], memberships.Calls);
        Assert.Equal(1, gateway.Calls);
    }

    private static FakeMembershipGateway Memberships(StoredBooking booking) =>
        new()
        {
            Read = MembershipGatewayResult<StoredMembership>.Done(FakeMembershipGateway.Membership(new DateOnly(2027, 6, 29), "M3", booking))
        };

    private static GetPatronUseCase UseCase(
        FakeGetPatronGateway gateway,
        FakeMembershipGateway? memberships = null,
        PatronStanding? standing = null) =>
        new(gateway, new BookedTypeSwitch(memberships ?? new FakeMembershipGateway()), standing ?? PatronStandings.Of(), LibraryCalendars.On());
}
