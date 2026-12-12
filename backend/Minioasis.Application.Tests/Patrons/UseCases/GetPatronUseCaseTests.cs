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
        Assert.Same(Record, result.Value);
        Assert.Equal(42, gateway.LastPatronId!.Value);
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

        Assert.Same(Switched, result.Value);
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

        Assert.Same(Switched, result.Value);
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

        Assert.Same(booked, result.Value);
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
        Assert.Equal(booked, result.Value);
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

        Assert.Same(stillBooked, result.Value);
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

        Assert.Same(booked, result.Value);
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

        Assert.Same(booked, result.Value);
        Assert.Equal(["read"], memberships.Calls);
        Assert.Equal(1, gateway.Calls);
    }

    private static FakeMembershipGateway Memberships(StoredBooking booking) =>
        new()
        {
            Read = MembershipGatewayResult<StoredMembership>.Done(FakeMembershipGateway.Membership(new DateOnly(2027, 6, 29), "M3", booking))
        };

    private static GetPatronUseCase UseCase(FakeGetPatronGateway gateway, FakeMembershipGateway? memberships = null) =>
        new(gateway, new BookedTypeSwitch(memberships ?? new FakeMembershipGateway()), LibraryCalendars.On());
}
