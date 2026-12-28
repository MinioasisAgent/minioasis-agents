using Minioasis.Application.Memberships.Errors;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Memberships.Requests;
using Minioasis.Application.Memberships.Responses;
using Minioasis.Application.Memberships.UseCases;
using Minioasis.Application.Notices.Models;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Memberships.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Minioasis.Application.Tests.Shared.TestDoubles;
using Xunit;
using static Minioasis.Application.Tests.Memberships.TestDoubles.MembershipTypes;

namespace Minioasis.Application.Tests.Memberships.UseCases;

/// <summary><c>upgradeMembership</c> (brief 029, rules 1 to 5 and 11, and part 5). Today is 12/12/2026.</summary>
public sealed class UpgradeMembershipUseCaseTests
{
    private static readonly DateOnly YearlyExpiry = new(2027, 6, 29);
    private static readonly DateOnly MonthlyExpiry = new(2026, 12, 23);

    [Fact]
    public async Task Rule_5_charges_then_changes_the_type_then_pays_the_charge()
    {
        var gateway = Gateway(YearlyExpiry, "GOLD");

        var result = await ExecuteAsync(gateway, "PLAT", 27.40m, "2027-06-29");

        Assert.Equal(new UpgradeResponse("PLAT", YearlyExpiry, 27.40m, MembershipPayment.Recorded, null), result.Value);
        Assert.Equal(["read", "charge", "update", "pay", "save fee"], gateway.Calls);
        Assert.Equal((MembershipCharge.Upgrade, 27.40m), gateway.Charged);
        Assert.Equal(new MembershipUpdate("PLAT", null, null), gateway.Updated!.Value.Update);
        Assert.Equal((FakeMembershipGateway.ChargeNumber, 27.40m), (gateway.Paid!.Value.Charge.Value, gateway.Paid.Value.Amount));
        Assert.Equal(42, gateway.LastPatronId!.Value);
    }

    [Fact]
    public async Task Rule_5_from_1_month_to_1_year_also_writes_the_new_expiration_date()
    {
        var gateway = Gateway(MonthlyExpiry, "MONTH");

        var result = await ExecuteAsync(gateway, "GOLD", 96.00m, "2026-12-23");

        Assert.Equal(new UpgradeResponse("GOLD", new DateOnly(2027, 12, 11), 96.00m, MembershipPayment.Recorded, null), result.Value);
        Assert.Equal(new MembershipUpdate("GOLD", new DateOnly(2027, 12, 11), null), gateway.Updated!.Value.Update);
    }

    [Fact]
    public async Task Rule_5_an_amount_of_0_skips_the_charge_and_the_payment()
    {
        // 100.00 × 1 ÷ 365 and 100.01 × 1 ÷ 365 both round to 0.27.
        var nearlyGold = Gold with
        {
            Code = "GOLDPLUS",
            Name = "Gold plus",
            EnrolmentFee = 100.01m
        };
        var gateway = Gateway(LibraryCalendars.Today, "GOLD");

        var result = await ExecuteAsync(gateway, "GOLDPLUS", 0m, "2026-12-12", [Gold, nearlyGold]);

        Assert.Equal(new UpgradeResponse("GOLDPLUS", LibraryCalendars.Today, 0m, MembershipPayment.None, null), result.Value);
        Assert.Equal(["read", "update", "save fee"], gateway.Calls);
    }

    [Theory]
    [InlineData("27.39", "2027-06-29")]
    [InlineData("27.41", "2027-06-29")]
    [InlineData("27.40", "2027-06-28")]
    public async Task Rule_4_an_amount_or_an_expiration_date_that_differs_is_refused_without_a_write(string amount, string expiryDate)
    {
        var gateway = Gateway(YearlyExpiry, "GOLD");

        var result = await ExecuteAsync(gateway, "PLAT", decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), expiryDate);

        Assert.Same(MembershipErrorDefinitions.Changed, result.Error!.Definition);
        Assert.Equal(0, gateway.Writes);
    }

    [Theory]
    [InlineData("SILVER", "GOLD")]
    [InlineData("GOLD", "GOLD")]
    [InlineData("MONTH", "GOLD")]
    [InlineData("PLAT", "ODD")]
    public async Task Rule_1_a_type_that_is_not_an_upgrade_is_refused_without_a_write(string chosen, string current)
    {
        var gateway = Gateway(YearlyExpiry, current);

        var result = await ExecuteAsync(gateway, chosen, 0m, "2027-06-29");

        Assert.Same(MembershipErrorDefinitions.NotAnUpgrade, result.Error!.Definition);
        Assert.Equal(0, gateway.Writes);
    }

    [Fact]
    public async Task An_expired_membership_is_refused_without_a_write()
    {
        var gateway = Gateway(new DateOnly(2026, 12, 11), "GOLD");

        var result = await ExecuteAsync(gateway, "PLAT", 0.41m, "2026-12-11");

        Assert.Same(MembershipErrorDefinitions.Expired, result.Error!.Definition);
        Assert.Equal(0, gateway.Writes);
    }

    [Fact]
    public async Task Rule_030_4_a_terminated_patron_is_refused_without_a_write()
    {
        var gateway = new FakeMembershipGateway
        {
            Read = FakeMembershipGateway.Membership(YearlyExpiry, terminationId: 77)
        };

        var result = await ExecuteAsync(gateway, "PLAT", 27.40m, "2027-06-29");

        Assert.Same(PatronErrorDefinitions.Terminated, result.Error!.Definition);
        Assert.Equal(0, gateway.Writes);
    }

    [Fact]
    public async Task Rule_8_an_upgrade_while_a_type_is_booked_is_refused_with_the_type_and_its_day()
    {
        var gateway = Gateway(YearlyExpiry, "GOLD", new StoredBooking(998, "SILVER", new DateOnly(2027, 6, 30)));

        var result = await ExecuteAsync(gateway, "PLAT", 27.40m, "2027-06-29");

        Assert.Same(MembershipErrorDefinitions.TypeBooked, result.Error!.Definition);
        Assert.Equal("C Silver", result.Error.Metadata["type"]);
        Assert.Equal("30/06/2027", result.Error.Metadata["date"]);
        Assert.Equal(0, gateway.Writes);
    }

    [Fact]
    public async Task Rule_3_a_credit_larger_than_the_new_fee_is_refused_without_a_write()
    {
        var monthly = Monthly with
        {
            EnrolmentFee = 60m
        };
        var cheapYear = Gold with
        {
            EnrolmentFee = 80m
        };
        var gateway = Gateway(new DateOnly(2027, 1, 25), "MONTH");

        var result = await ExecuteAsync(gateway, "GOLD", 0m, "2027-01-25", [monthly, cheapYear]);

        Assert.Same(MembershipErrorDefinitions.CreditExceedsFee, result.Error!.Definition);
        Assert.Equal(0, gateway.Writes);
    }

    [Theory]
    [InlineData(null, "1.00", "2027-06-29")]
    [InlineData("", "1.00", "2027-06-29")]
    [InlineData("ELEVENCHARS", "1.00", "2027-06-29")]
    [InlineData("PLAT", null, "2027-06-29")]
    [InlineData("PLAT", "-0.01", "2027-06-29")]
    [InlineData("PLAT", "27.401", "2027-06-29")]
    [InlineData("PLAT", "27.40", null)]
    [InlineData("PLAT", "27.40", "29/06/2027")]
    [InlineData("PLAT", "27.40", "2027-02-30")]
    public async Task An_invalid_body_is_refused_without_calling_koha(string? patronTypeId, string? amount, string? expiryDate)
    {
        var gateway = Gateway(YearlyExpiry, "GOLD");
        var request = new ChangeMembershipRequest(
            "42",
            patronTypeId,
            amount is null ? null : decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture),
            expiryDate);

        var result = await UseCase(gateway, All).ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Same(RequestErrorDefinitions.InvalidRequest, result.Error!.Definition);
        Assert.Empty(gateway.Calls);
    }

    [Fact]
    public async Task An_unknown_type_or_a_staff_category_is_an_invalid_patron_type()
    {
        var gateway = Gateway(YearlyExpiry, "GOLD");

        var unknown = await ExecuteAsync(gateway, "NOPE", 1m, "2027-06-29");
        var staff = await ExecuteAsync(gateway, "STAFF", 1m, "2027-06-29");

        Assert.Same(PatronErrorDefinitions.InvalidPatronType, unknown.Error!.Definition);
        Assert.Same(PatronErrorDefinitions.InvalidPatronType, staff.Error!.Definition);
        Assert.Equal(0, gateway.Writes);
    }

    [Fact]
    public async Task A_type_without_a_usable_length_is_refused_as_in_brief_028()
    {
        var gateway = Gateway(YearlyExpiry, "GOLD");

        var result = await ExecuteAsync(gateway, "ODD", 1m, "2027-06-29");

        Assert.Same(PatronErrorDefinitions.UnusableMembershipLength, result.Error!.Definition);
        Assert.Equal(0, gateway.Writes);
    }

    [Fact]
    public async Task Rule_10_a_patron_whose_record_is_not_found_answers_as_get_patron_does()
    {
        var gateway = new FakeMembershipGateway { Read = null };

        var result = await ExecuteAsync(gateway, "PLAT", 27.40m, "2027-06-29");

        Assert.Same(PatronErrorDefinitions.NotFound, result.Error!.Definition);
        Assert.Equal(0, gateway.Writes);
    }

    [Fact]
    public async Task Rule_10_a_patron_of_a_staff_category_is_not_found()
    {
        var gateway = Gateway(YearlyExpiry, "STAFF");

        var result = await ExecuteAsync(gateway, "PLAT", 27.40m, "2027-06-29");

        Assert.Same(PatronErrorDefinitions.NotFound, result.Error!.Definition);
        Assert.Equal(0, gateway.Writes);
    }

    [Fact]
    public async Task Part_5_when_the_charge_fails_the_koha_failure_is_thrown_and_nothing_else_is_written()
    {
        var gateway = Gateway(YearlyExpiry, "GOLD");
        gateway.Failures["charge"] = KohaFailure.Unavailable();

        await Assert.ThrowsAsync<KohaFailedException>(() => ExecuteAsync(gateway, "PLAT", 27.40m, "2027-06-29"));

        Assert.Equal(["read", "charge"], gateway.Calls);
    }

    [Fact]
    public async Task Part_5_when_the_type_change_fails_after_the_charge_the_answer_is_200_stopped_at_the_patron_type_without_a_payment()
    {
        var gateway = Gateway(YearlyExpiry, "GOLD");
        gateway.Failures["update"] = KohaFailure.Unavailable();

        var result = await ExecuteAsync(gateway, "PLAT", 27.40m, "2027-06-29");

        Assert.Equal(new UpgradeResponse("PLAT", YearlyExpiry, 27.40m, MembershipPayment.NotConfirmed, UpgradeStep.PatronType), result.Value);
        Assert.Equal(["read", "charge", "update"], gateway.Calls);
    }

    [Fact]
    public async Task Part_5_when_the_payment_fails_the_answer_is_200_stopped_at_the_payment()
    {
        var gateway = Gateway(YearlyExpiry, "GOLD");
        gateway.Failures["pay"] = KohaFailure.Unavailable();

        var result = await ExecuteAsync(gateway, "PLAT", 27.40m, "2027-06-29");

        Assert.Equal(new UpgradeResponse("PLAT", YearlyExpiry, 27.40m, MembershipPayment.NotConfirmed, UpgradeStep.Payment), result.Value);
    }

    [Fact]
    public async Task Part_5_with_an_amount_of_0_a_failed_type_change_is_the_first_write_and_answers_the_koha_error()
    {
        var nearlyGold = Gold with
        {
            Code = "GOLDPLUS",
            Name = "Gold plus",
            EnrolmentFee = 100.01m
        };
        var gateway = Gateway(LibraryCalendars.Today, "GOLD");
        gateway.Failures["update"] = KohaFailure.Unavailable();

        await Assert.ThrowsAsync<KohaFailedException>(() => ExecuteAsync(gateway, "GOLDPLUS", 0m, "2026-12-12", [Gold, nearlyGold]));
    }

    [Fact]
    public async Task Brief_038_step_13_a_finished_upgrade_is_announced_with_the_name_of_the_new_type()
    {
        var notices = new RecordingPatronNoticeGateway();

        await ExecuteAsync(Gateway(YearlyExpiry, "GOLD"), "PLAT", 27.40m, "2027-06-29", notices: notices);

        Assert.Equal(
            new PatronNotice.MembershipUpgraded(PatronId.TryCreate(42, out var patronId) ? patronId : throw new InvalidOperationException(), "B Platinum", 27.40m, YearlyExpiry),
            Assert.Single(Assert.Single(notices.Actions)));
    }

    [Fact]
    public async Task Brief_038_step_13_an_upgrade_that_stopped_half_way_sends_no_notice()
    {
        var gateway = Gateway(YearlyExpiry, "GOLD");
        gateway.Failures["pay"] = KohaFailure.Unavailable();
        var notices = new RecordingPatronNoticeGateway();

        await ExecuteAsync(gateway, "PLAT", 27.40m, "2027-06-29", notices: notices);

        Assert.Empty(notices.Actions);
    }

    /// <summary>The credit is 80.00 × 200 ÷ 365 = 43.84, so the amount is 82.19 − 43.84 = 38.35.</summary>
    [Fact]
    public async Task Rules_3_and_4_the_charge_and_the_guard_use_the_fee_paid()
    {
        var stored = new StoredPaidFee(501, new PaidFee("GOLD", 80m));
        var gateway = Gateway(YearlyExpiry, "GOLD", paidFee: stored);

        var todaysFee = await ExecuteAsync(gateway, "PLAT", 27.40m, "2027-06-29");
        var feePaid = await ExecuteAsync(gateway, "PLAT", 38.35m, "2027-06-29");

        Assert.Same(MembershipErrorDefinitions.Changed, todaysFee.Error!.Definition);
        Assert.Equal(38.35m, feePaid.Value!.Amount);
        Assert.Equal((MembershipCharge.Upgrade, 38.35m), gateway.Charged);
    }

    /// <summary>The fee of the current type fell after the patron paid 200.00: the credit of 109.59 is above 82.19.</summary>
    [Fact]
    public async Task Rule_3_a_fee_paid_whose_credit_is_larger_than_the_new_type_costs_is_refused_without_a_write()
    {
        var gateway = Gateway(YearlyExpiry, "GOLD", paidFee: new StoredPaidFee(501, new PaidFee("GOLD", 200m)));

        var result = await ExecuteAsync(gateway, "PLAT", 0m, "2027-06-29");

        Assert.Same(MembershipErrorDefinitions.CreditExceedsFee, result.Error!.Definition);
        Assert.Equal(0, gateway.Writes);
    }

    [Fact]
    public async Task Rule_11_an_upgrade_replaces_the_fee_paid_after_the_payment_with_the_whole_fee_of_the_new_type()
    {
        var gateway = Gateway(YearlyExpiry, "GOLD", paidFee: new StoredPaidFee(501, new PaidFee("GOLD", 100m)));

        await ExecuteAsync(gateway, "PLAT", 27.40m, "2027-06-29");

        Assert.Equal(["read", "charge", "update", "pay", "remove", "save fee"], gateway.Calls);
        Assert.Equal([501], gateway.RemovedAttributes);
        Assert.Equal(new PaidFee("PLAT", 150m), gateway.SavedFee);
    }

    [Fact]
    public async Task Rule_11_an_entry_that_cannot_be_read_is_replaced_too()
    {
        var gateway = Gateway(YearlyExpiry, "GOLD", paidFee: new StoredPaidFee(501, null));

        await ExecuteAsync(gateway, "PLAT", 27.40m, "2027-06-29");

        Assert.Equal([501], gateway.RemovedAttributes);
        Assert.Equal(new PaidFee("PLAT", 150m), gateway.SavedFee);
    }

    [Theory]
    [InlineData("remove", null)]
    [InlineData("save fee", "PLAT")]
    public async Task Rule_11_a_failed_save_changes_neither_the_answer_nor_the_notice(string failed, string? savedType)
    {
        var gateway = Gateway(YearlyExpiry, "GOLD", paidFee: new StoredPaidFee(501, new PaidFee("GOLD", 100m)));
        gateway.Failures[failed] = KohaFailure.Unavailable();
        var notices = new RecordingPatronNoticeGateway();

        var result = await ExecuteAsync(gateway, "PLAT", 27.40m, "2027-06-29", notices: notices);

        Assert.Equal(new UpgradeResponse("PLAT", YearlyExpiry, 27.40m, MembershipPayment.Recorded, null), result.Value);
        Assert.Single(notices.Actions);
        // When the old entry could not be deleted, no new one is added beside it.
        Assert.Equal(savedType, gateway.SavedFee?.PatronTypeId);
    }

    [Theory]
    [InlineData("update")]
    [InlineData("pay")]
    public async Task Rule_11_and_part_5_an_upgrade_that_stopped_half_way_leaves_the_fee_paid_unchanged(string failed)
    {
        var gateway = Gateway(YearlyExpiry, "GOLD", paidFee: new StoredPaidFee(501, new PaidFee("GOLD", 100m)));
        gateway.Failures[failed] = KohaFailure.Unavailable();

        await ExecuteAsync(gateway, "PLAT", 27.40m, "2027-06-29");

        Assert.Empty(gateway.RemovedAttributes);
        Assert.Null(gateway.SavedFee);
    }

    private static FakeMembershipGateway Gateway(DateOnly expiryDate, string categoryCode, StoredBooking? booking = null, StoredPaidFee? paidFee = null) =>
        new()
        {
            Read = FakeMembershipGateway.Membership(expiryDate, categoryCode, booking, paidFee: paidFee)
        };

    private static UpgradeMembershipUseCase UseCase(FakeMembershipGateway gateway, PatronCategory[] types, RecordingPatronNoticeGateway? notices = null) =>
        new(
            new MembershipReader(new FakeListPatronCategoriesGateway(types), gateway),
            gateway,
            new PaidFeeSaving(gateway),
            notices ?? new RecordingPatronNoticeGateway(),
            LibraryCalendars.On());

    private static Task<ApplicationResult<UpgradeResponse>> ExecuteAsync(
        FakeMembershipGateway gateway,
        string patronTypeId,
        decimal amount,
        string expiryDate,
        PatronCategory[]? types = null,
        RecordingPatronNoticeGateway? notices = null) =>
        UseCase(gateway, types ?? All, notices)
            .ExecuteAsync(new ChangeMembershipRequest("42", patronTypeId, amount, expiryDate), TestContext.Current.CancellationToken);
}
