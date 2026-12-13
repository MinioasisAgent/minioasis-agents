using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Outcomes;
using Minioasis.Application.Fines.Results;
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

        Assert.Equal(new PatronStatus(state, reason, owed, deposit ?? 0, null, null), result.Value!.Status);
    }

    [Fact]
    public async Task Rule_030_2_the_status_uses_the_balance_in_koha_not_the_charges_owed()
    {
        var gateway = new FakeGetPatronGateway(GetPatronGatewayResult.Found(Record));
        var accounts = new FakePatronAccountGateway();
        var standing = PatronStandings.Of(deposit: 50, accounts: accounts);
        accounts.Account = FinesGatewayResult<PatronAccount>.Read(FakePatronAccountGateway.AccountOf(60m, 20m));

        var result = await UseCase(gateway, standing: standing).ExecuteAsync(new GetPatronRequest("42"), TestContext.Current.CancellationToken);

        Assert.Equal(new PatronStatus(PatronState.Active, null, 40m, 50, null, null), result.Value!.Status);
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
            new PatronStatus(PatronState.Terminated, null, 80m, 50m, new DateOnly(2027, 2, 1), TerminationReason.RulesBroken),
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
