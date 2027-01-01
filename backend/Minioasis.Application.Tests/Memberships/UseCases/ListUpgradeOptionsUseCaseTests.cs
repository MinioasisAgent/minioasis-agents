using Minioasis.Application.Deposits.UseCases;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Memberships.Requests;
using Minioasis.Application.Memberships.Responses;
using Minioasis.Application.Memberships.UseCases;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Memberships.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Xunit;
using static Minioasis.Application.Tests.Memberships.TestDoubles.MembershipTypes;

namespace Minioasis.Application.Tests.Memberships.UseCases;

/// <summary><c>listUpgradeOptions</c> (brief 029, part 2, steps 2 and 3, and rules 1 to 3 and 11). Today is 12/12/2026.</summary>
public sealed class ListUpgradeOptionsUseCaseTests
{
    [Fact]
    public async Task Part_2_step_3_first_example_yearly_to_yearly_keeps_the_expiration_date_and_charges_the_prorated_difference()
    {
        var gateway = Gateway(new DateOnly(2027, 6, 29), "GOLD");

        var result = await ExecuteAsync(gateway, Gold, Platinum);

        var option = Assert.Single(result.Value!.Options);
        Assert.Equal(
            new UpgradeOptionResponse("PLAT", "B Platinum", 200, 100m, 365, 54.79m, 150m, 365, 82.19m, 27.40m, new DateOnly(2027, 6, 29), false, 30m),
            option);
        Assert.Null(result.Value.UnavailableBecause);
        Assert.Equal(0, gateway.Writes);
    }

    [Fact]
    public async Task Part_2_step_3_second_example_monthly_to_yearly_starts_a_new_year_and_charges_the_yearly_fee_minus_the_credit()
    {
        var yearly = Gold with
        {
            Code = "YEAR",
            Name = "Yearly"
        };
        var gateway = Gateway(new DateOnly(2026, 12, 23), "MONTH");
        gateway.Accounts.HoldDeposit(0m);

        var result = await ExecuteAsync(gateway, Monthly, yearly);

        var option = Assert.Single(result.Value!.Options);
        Assert.Equal(
            new UpgradeOptionResponse("YEAR", "Yearly", 12, 10m, 30, 4.00m, 100m, 365, 100m, 96.00m, new DateOnly(2027, 12, 11), true, 50m),
            option);
    }

    /// <summary>
    /// 2.25 × 3 ÷ 30 = 0.225 is rounded away from zero to 0.23, and the amount is 0.45 − 0.23 = 0.22: the difference of
    /// the rounded lines, not the rounded difference 0.23.
    /// </summary>
    [Fact]
    public async Task Rule_3_rounds_each_line_half_away_from_zero_and_the_amount_is_the_difference_of_the_rounded_lines()
    {
        var cheap = new PatronCategory("CHEAP", "Cheap", 2.25m, IsStaff: false, MembershipMonths: 1);
        var dear = new PatronCategory("DEAR", "Dear", 4.50m, IsStaff: false, MembershipMonths: 1);
        var gateway = Gateway(new DateOnly(2026, 12, 14), "CHEAP");

        var result = await ExecuteAsync(gateway, cheap, dear);

        var option = Assert.Single(result.Value!.Options);
        Assert.Equal((3, 0.23m, 0.45m, 0.22m), (option.DaysLeft, option.Credit, option.NewTypeCost, option.Amount));
    }

    [Fact]
    public async Task Rule_1_lists_only_dearer_types_of_the_same_length_in_the_order_of_the_patron_type_list()
    {
        var diamond = Platinum with
        {
            Code = "DIAM",
            Name = "A Diamond",
            EnrolmentFee = 300m
        };
        var sameFee = Gold with
        {
            Code = "GOLD2",
            Name = "Gold too"
        };
        var gateway = Gateway(new DateOnly(2027, 6, 29), "GOLD");

        var result = await ExecuteAsync(gateway, [.. All, diamond, sameFee]);

        Assert.Equal(["DIAM", "PLAT"], result.Value!.Options.Select(option => option.PatronTypeId));
    }

    [Fact]
    public async Task Rule_1_a_monthly_membership_may_move_to_any_yearly_type_or_a_dearer_monthly_type()
    {
        var dearMonthly = Monthly with
        {
            Code = "MONTH2",
            Name = "D Monthly plus",
            EnrolmentFee = 20m
        };
        var gateway = Gateway(new DateOnly(2026, 12, 23), "MONTH");

        var result = await ExecuteAsync(gateway, [.. All, dearMonthly]);

        Assert.Equal(["GOLD", "PLAT", "SILVER", "MONTH2"], result.Value!.Options.Select(option => option.PatronTypeId));
    }

    [Fact]
    public async Task Rule_1_a_type_without_a_usable_length_has_no_upgrade()
    {
        var gateway = Gateway(new DateOnly(2027, 6, 29), "ODD");

        var result = await ExecuteAsync(gateway, All);

        Assert.Null(result.Value!.UnavailableBecause);
        Assert.Empty(result.Value.Options);
    }

    [Fact]
    public async Task Rule_3_a_yearly_type_whose_fee_is_below_the_credit_is_not_offered()
    {
        // A monthly membership renewed ahead has 45 days left: a credit of 60.00 × 45 ÷ 30 = 90.00.
        var monthly = Monthly with
        {
            EnrolmentFee = 60m
        };
        var cheapYear = Gold with
        {
            EnrolmentFee = 80m
        };
        var gateway = Gateway(new DateOnly(2027, 1, 25), "MONTH");

        var result = await ExecuteAsync(gateway, monthly, cheapYear, Platinum);

        Assert.Equal(["PLAT"], result.Value!.Options.Select(option => option.PatronTypeId));
    }

    [Fact]
    public async Task Rule_030_9_a_terminated_patron_has_no_upgrade_also_when_expired()
    {
        var gateway = new FakeMembershipGateway
        {
            Read = FakeMembershipGateway.Membership(new DateOnly(2026, 12, 11), terminationId: 77)
        };

        var result = await ExecuteAsync(gateway, All);

        Assert.Equal(UpgradeUnavailableReason.Terminated, result.Value!.UnavailableBecause);
        Assert.Empty(result.Value.Options);
        Assert.Equal(0, gateway.Writes);
    }

    [Fact]
    public async Task Part_2_step_2_an_expired_membership_has_no_upgrade()
    {
        var gateway = Gateway(new DateOnly(2026, 12, 11), "GOLD");

        var result = await ExecuteAsync(gateway, All);

        Assert.Equal(new UpgradeOptionsResponse(UpgradeUnavailableReason.Expired, null, null, []), result.Value! with
        {
            Options = []
        });
        Assert.Empty(result.Value!.Options);
    }

    [Fact]
    public async Task Part_2_step_2_a_membership_that_expires_today_still_has_one_day_left()
    {
        var gateway = Gateway(LibraryCalendars.Today, "GOLD");

        var result = await ExecuteAsync(gateway, Gold, Platinum);

        Assert.Equal(1, Assert.Single(result.Value!.Options).DaysLeft);
    }

    [Fact]
    public async Task Rule_8_a_booked_type_prevents_an_upgrade_and_is_named()
    {
        var gateway = Gateway(new DateOnly(2027, 6, 29), "GOLD", new StoredBooking(998, "SILVER", new DateOnly(2027, 6, 30)));

        var result = await ExecuteAsync(gateway, All);

        Assert.Equal(UpgradeUnavailableReason.TypeBooked, result.Value!.UnavailableBecause);
        Assert.Equal(("SILVER", new DateOnly(2027, 6, 30)), (result.Value.BookedPatronTypeId, result.Value.BookedFrom));
        Assert.Empty(result.Value.Options);
    }

    [Fact]
    public async Task Rule_10_a_patron_of_a_staff_category_is_not_found()
    {
        var gateway = Gateway(new DateOnly(2027, 6, 29), "STAFF");

        var result = await ExecuteAsync(gateway, All);

        Assert.Same(PatronErrorDefinitions.NotFound, result.Error!.Definition);
        Assert.Equal("42", result.Error.Metadata["id"]);
    }

    [Fact]
    public async Task Rule_10_a_patron_that_is_not_found_gives_its_error()
    {
        var gateway = new FakeMembershipGateway { Read = null };

        var result = await ExecuteAsync(gateway, All);

        Assert.Equal("patrons.not_found", result.Error!.Definition.Code);
    }

    [Fact]
    public async Task An_invalid_patron_number_is_refused_without_calling_koha()
    {
        var gateway = new FakeMembershipGateway();

        var result = await ExecuteAsync(gateway, All, "0");

        Assert.Same(PatronErrorDefinitions.InvalidIdentifier, result.Error!.Definition);
        Assert.Empty(gateway.Calls);
    }

    /// <summary>With 200 days left, a fee paid of 80.00 gives a credit of 43.84, and today's fee would give 54.79.</summary>
    [Theory]
    [InlineData("80.00", "43.84", "38.35")]
    [InlineData("0.00", "0.00", "82.19")]
    public async Task Rules_3_and_11_the_credit_and_the_current_fee_are_the_fee_paid_for_the_current_type(string paid, string credit, string amount)
    {
        var gateway = Gateway(new DateOnly(2027, 6, 29), "GOLD", paidFee: new StoredPaidFee(501, new PaidFee("GOLD", Amount(paid))));

        var result = await ExecuteAsync(gateway, Gold, Platinum);

        var option = Assert.Single(result.Value!.Options);
        Assert.Equal(
            (Amount(paid), Amount(credit), 82.19m, Amount(amount)),
            (option.CurrentFee, option.Credit, option.NewTypeCost, option.Amount));
    }

    [Fact]
    public async Task Rules_3_and_11_from_1_month_to_1_year_the_credit_is_the_fee_paid_too()
    {
        var gateway = Gateway(new DateOnly(2026, 12, 23), "MONTH", paidFee: new StoredPaidFee(501, new PaidFee("MONTH", 6m)));

        var result = await ExecuteAsync(gateway, Monthly, Gold);

        var option = Assert.Single(result.Value!.Options);
        Assert.Equal((6m, 2.40m, 97.60m), (option.CurrentFee, option.Credit, option.Amount));
    }

    public static TheoryData<string, StoredPaidFee?> FeesThatDoNotCount => new()
    {
        { "missing", null },
        { "unreadable", new StoredPaidFee(501, null) },
        { "of another type", new StoredPaidFee(501, new PaidFee("SILVER", 50m)) },
    };

    [Theory]
    [MemberData(nameof(FeesThatDoNotCount))]
    public async Task Rule_11_without_a_fee_paid_for_the_current_type_the_credit_uses_its_fee_today(string because, StoredPaidFee? paidFee)
    {
        var gateway = Gateway(new DateOnly(2027, 6, 29), "GOLD", paidFee: paidFee);

        var result = await ExecuteAsync(gateway, Gold, Platinum);

        var option = Assert.Single(result.Value!.Options);
        Assert.True((option.CurrentFee, option.Credit, option.Amount) == (100m, 54.79m, 27.40m), because);
    }

    [Fact]
    public async Task Rule_1_compares_the_fees_of_today_and_not_the_fee_paid()
    {
        // SILVER costs 50.00 today: more than the fee paid, but less than GOLD costs today.
        var gateway = Gateway(new DateOnly(2027, 6, 29), "GOLD", paidFee: new StoredPaidFee(501, new PaidFee("GOLD", 10m)));

        var result = await ExecuteAsync(gateway, All);

        Assert.Equal(["PLAT"], result.Value!.Options.Select(option => option.PatronTypeId));
    }

    [Fact]
    public async Task Brief_060_decision_4_the_deposit_difference_uses_the_deposit_held_and_not_the_deposit_of_the_current_type()
    {
        var gateway = Gateway(new DateOnly(2027, 6, 29), "GOLD");
        gateway.Accounts.HoldDeposit(30.50m);

        var result = await ExecuteAsync(gateway, Gold, Platinum);

        Assert.Equal(49.50m, Assert.Single(result.Value!.Options).DepositDifference);
    }

    private static decimal Amount(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);

    private static FakeMembershipGateway Gateway(DateOnly expiryDate, string categoryCode, StoredBooking? booking = null, StoredPaidFee? paidFee = null) =>
        new()
        {
            Read = FakeMembershipGateway.Membership(expiryDate, categoryCode, booking, paidFee: paidFee)
        };

    private static Task<ApplicationResult<UpgradeOptionsResponse>> ExecuteAsync(FakeMembershipGateway gateway, params PatronCategory[] types) =>
        ExecuteAsync(gateway, types, "42");

    private static Task<ApplicationResult<UpgradeOptionsResponse>> ExecuteAsync(FakeMembershipGateway gateway, PatronCategory[] types, string patronId) =>
        new ListUpgradeOptionsUseCase(new MembershipReader(new FakeListPatronCategoriesGateway(types), gateway), new DepositReader(gateway.Accounts), LibraryCalendars.On())
            .ExecuteAsync(new MembershipOptionsRequest(patronId), TestContext.Current.CancellationToken);
}
