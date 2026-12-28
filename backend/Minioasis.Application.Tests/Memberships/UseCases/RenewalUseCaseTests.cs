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

/// <summary><c>listRenewalOptions</c> and <c>renewMembership</c> (brief 029, rules 6 to 8 and 11, and part 5). Today is 12/12/2026.</summary>
public sealed class RenewalUseCaseTests
{
    private static readonly DateOnly Expiry = new(2027, 6, 29);
    private static readonly DateOnly Start = new(2027, 6, 30);
    private static readonly StoredBooking SilverBooking = new(998, "SILVER", Start);

    [Fact]
    public async Task Rule_6_options_of_an_unexpired_membership_start_the_day_after_the_expiration_date()
    {
        var gateway = Gateway(Expiry, "GOLD");

        var result = await ListAsync(gateway);

        Assert.Equal("GOLD", result.Value!.LastTermPatronTypeId);
        Assert.Equal(
            [
                new RenewalOptionResponse("GOLD", "A Gold", Start, new DateOnly(2028, 6, 28), 100m, null, 0m),
                new RenewalOptionResponse("PLAT", "B Platinum", Start, new DateOnly(2028, 6, 28), 150m, Start, 30m),
                new RenewalOptionResponse("SILVER", "C Silver", Start, new DateOnly(2028, 6, 28), 50m, Start, -20m),
                new RenewalOptionResponse("MONTH", "D Monthly", Start, new DateOnly(2027, 7, 29), 10m, Start, -50m),
            ],
            result.Value.Options);
        Assert.Equal(0, gateway.Writes);
    }

    [Fact]
    public async Task Rule_6_options_of_an_expired_membership_start_today_and_change_the_type_at_once()
    {
        var gateway = Gateway(new DateOnly(2026, 12, 11), "GOLD");

        var result = await ListAsync(gateway);

        var today = LibraryCalendars.Today;
        Assert.All(result.Value!.Options, option => Assert.Equal(today, option.Start));
        Assert.Equal([null, today, today, today], result.Value.Options.Select(option => option.TypeChangesOn));
    }

    [Fact]
    public async Task Rule_8_options_while_a_type_is_booked_name_it_as_the_last_terms_type()
    {
        var gateway = Gateway(new DateOnly(2028, 6, 28), "GOLD", SilverBooking);

        var result = await ListAsync(gateway);

        Assert.Equal("SILVER", result.Value!.LastTermPatronTypeId);
        var silver = Assert.Single(result.Value.Options, option => option.PatronTypeId == "SILVER");
        Assert.Equal((new DateOnly(2028, 6, 29), Start), (silver.Start, silver.TypeChangesOn));
    }

    [Fact]
    public async Task Rule_7_a_renewal_with_the_same_type_charges_extends_and_pays()
    {
        var gateway = Gateway(Expiry, "GOLD");

        var result = await RenewAsync(gateway, "GOLD", 100m, "2027-06-29");

        Assert.Equal(new RenewalResponse(new DateOnly(2028, 6, 28), null, null, 100m, MembershipPayment.Recorded, null), result.Value);
        Assert.Equal(["read", "charge", "update", "pay", "save fee"], gateway.Calls);
        Assert.Equal((MembershipCharge.Renewal, 100m), gateway.Charged);
        Assert.Equal(new MembershipUpdate("GOLD", new DateOnly(2028, 6, 28), LibraryCalendars.Today), gateway.Updated!.Value.Update);
        Assert.Equal(100m, gateway.Paid!.Value.Amount);
    }

    [Fact]
    public async Task Rules_7_and_8_another_type_for_an_unexpired_membership_is_booked_from_the_start_of_the_new_term()
    {
        var gateway = Gateway(Expiry, "GOLD");

        var result = await RenewAsync(gateway, "SILVER", 50m, "2027-06-29");

        Assert.Equal(new RenewalResponse(new DateOnly(2028, 6, 28), "SILVER", Start, 50m, MembershipPayment.Recorded, null), result.Value);
        Assert.Equal(["read", "charge", "book", "update", "pay", "save fee"], gateway.Calls);
        Assert.Equal(("SILVER", Start), gateway.Booked);
        Assert.Equal(new MembershipUpdate("GOLD", new DateOnly(2028, 6, 28), LibraryCalendars.Today), gateway.Updated!.Value.Update);
    }

    [Fact]
    public async Task Rules_6_and_7_an_expired_membership_starts_today_and_takes_the_new_type_at_once()
    {
        var gateway = Gateway(new DateOnly(2026, 12, 1), "GOLD");

        var result = await RenewAsync(gateway, "MONTH", 10m, "2026-12-01");

        Assert.Equal(new RenewalResponse(new DateOnly(2027, 1, 10), null, null, 10m, MembershipPayment.Recorded, null), result.Value);
        Assert.Equal(["read", "charge", "update", "pay", "save fee"], gateway.Calls);
        Assert.Equal(new MembershipUpdate("MONTH", new DateOnly(2027, 1, 10), LibraryCalendars.Today), gateway.Updated!.Value.Update);
    }

    [Fact]
    public async Task Rule_8_a_renewal_with_the_booked_type_writes_no_second_booking()
    {
        var gateway = Gateway(new DateOnly(2028, 6, 28), "GOLD", SilverBooking);

        var result = await RenewAsync(gateway, "SILVER", 50m, "2028-06-28");

        Assert.Equal(new RenewalResponse(new DateOnly(2029, 6, 28), "SILVER", Start, 50m, MembershipPayment.Recorded, null), result.Value);
        Assert.Equal(["read", "charge", "update", "pay", "save fee"], gateway.Calls);
    }

    [Fact]
    public async Task Part_5_a_renewal_repeated_after_it_stopped_at_the_booking_step_extends_the_membership()
    {
        // The first renewal booked SILVER from 30/06/2027 and stopped before the expiration date changed.
        var gateway = Gateway(Expiry, "GOLD", SilverBooking);

        var result = await RenewAsync(gateway, "SILVER", 50m, "2027-06-29");

        Assert.Equal(new RenewalResponse(new DateOnly(2028, 6, 28), "SILVER", Start, 50m, MembershipPayment.Recorded, null), result.Value);
        Assert.Equal(["read", "charge", "update", "pay", "save fee"], gateway.Calls);
    }

    [Theory]
    [InlineData("GOLD")]
    [InlineData("PLAT")]
    public async Task Rule_8_a_renewal_with_another_type_than_the_booked_one_is_refused_without_a_write(string chosen)
    {
        var gateway = Gateway(new DateOnly(2028, 6, 28), "GOLD", SilverBooking);

        var result = await RenewAsync(gateway, chosen, 100m, "2028-06-28");

        Assert.Same(MembershipErrorDefinitions.TypeBooked, result.Error!.Definition);
        Assert.Equal(("C Silver", "30/06/2027"), (result.Error.Metadata["type"], result.Error.Metadata["date"]));
        Assert.Equal(0, gateway.Writes);
    }

    [Theory]
    [InlineData("99.99", "2027-06-29")]
    [InlineData("100.00", "2028-06-28")]
    public async Task Rule_4_a_fee_or_an_expiration_date_that_differs_is_refused_without_a_write(string amount, string expiryDate)
    {
        // The second case is a renewal repeated after a lost answer: the first renewal changed the date.
        var gateway = Gateway(Expiry, "GOLD");

        var result = await RenewAsync(gateway, "GOLD", decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), expiryDate);

        Assert.Same(MembershipErrorDefinitions.Changed, result.Error!.Definition);
        Assert.Equal(0, gateway.Writes);
    }

    [Fact]
    public async Task Rule_7_a_fee_of_0_skips_the_charge_and_the_payment()
    {
        var free = Gold with
        {
            Code = "FREE",
            Name = "Free",
            EnrolmentFee = 0m
        };
        var gateway = Gateway(Expiry, "GOLD");

        var result = await RenewAsync(gateway, "FREE", 0m, "2027-06-29", [Gold, free]);

        Assert.Equal(new RenewalResponse(new DateOnly(2028, 6, 28), "FREE", Start, 0m, MembershipPayment.None, null), result.Value);
        Assert.Equal(["read", "book", "update", "save fee"], gateway.Calls);
    }

    [Fact]
    public async Task Unknown_and_unusable_types_and_an_invalid_body_are_refused_without_a_write()
    {
        var gateway = Gateway(Expiry, "GOLD");

        var unknown = await RenewAsync(gateway, "NOPE", 1m, "2027-06-29");
        var unusable = await RenewAsync(gateway, "ODD", 500m, "2027-06-29");
        var invalid = await RenewAsync(gateway, "GOLD", 100m, "tomorrow");

        Assert.Same(PatronErrorDefinitions.InvalidPatronType, unknown.Error!.Definition);
        Assert.Same(PatronErrorDefinitions.UnusableMembershipLength, unusable.Error!.Definition);
        Assert.Same(RequestErrorDefinitions.InvalidRequest, invalid.Error!.Definition);
        Assert.Equal(0, gateway.Writes);
    }

    [Fact]
    public async Task Part_5_when_the_charge_fails_the_answer_is_the_koha_error_and_nothing_else_is_written()
    {
        var gateway = Gateway(Expiry, "GOLD");
        gateway.Failures["charge"] = KohaFailure.Unavailable();

        await Assert.ThrowsAsync<KohaFailedException>(() => RenewAsync(gateway, "SILVER", 50m, "2027-06-29"));

        Assert.Equal(["read", "charge"], gateway.Calls);
    }

    [Fact]
    public async Task Part_5_when_the_booking_fails_after_the_charge_the_answer_is_200_stopped_at_next_type()
    {
        var gateway = Gateway(Expiry, "GOLD");
        gateway.Failures["book"] = KohaFailure.Unavailable();

        var result = await RenewAsync(gateway, "SILVER", 50m, "2027-06-29");

        Assert.Equal((MembershipPayment.NotConfirmed, RenewalStep.NextType), (result.Value!.Payment, result.Value.StoppedAt));
        Assert.Equal(["read", "charge", "book"], gateway.Calls);
    }

    [Fact]
    public async Task Part_5_when_the_new_expiration_date_fails_the_answer_is_200_stopped_at_membership()
    {
        var gateway = Gateway(Expiry, "GOLD");
        gateway.Failures["update"] = KohaFailure.Unavailable();

        var result = await RenewAsync(gateway, "GOLD", 100m, "2027-06-29");

        Assert.Equal((MembershipPayment.NotConfirmed, RenewalStep.Membership), (result.Value!.Payment, result.Value.StoppedAt));
        Assert.Equal(["read", "charge", "update"], gateway.Calls);
    }

    [Fact]
    public async Task Part_5_when_the_payment_fails_the_answer_is_200_stopped_at_payment()
    {
        var gateway = Gateway(Expiry, "GOLD");
        gateway.Failures["pay"] = KohaFailure.Unavailable();

        var result = await RenewAsync(gateway, "GOLD", 100m, "2027-06-29");

        Assert.Equal((MembershipPayment.NotConfirmed, RenewalStep.Payment), (result.Value!.Payment, result.Value.StoppedAt));
    }

    [Fact]
    public async Task Part_5_with_a_fee_of_0_the_booking_is_the_first_write_and_its_failure_answers_the_koha_error()
    {
        var free = Gold with
        {
            Code = "FREE",
            Name = "Free",
            EnrolmentFee = 0m
        };
        var gateway = Gateway(Expiry, "GOLD");
        gateway.Failures["book"] = KohaFailure.Unavailable();

        await Assert.ThrowsAsync<KohaFailedException>(() => RenewAsync(gateway, "FREE", 0m, "2027-06-29", [Gold, free]));

        Assert.Equal(["read", "book"], gateway.Calls);
    }

    [Fact]
    public async Task Part_5_with_a_fee_of_0_and_no_booking_the_expiration_date_is_the_first_write_and_its_failure_answers_the_koha_error()
    {
        var free = Gold with
        {
            Code = "FREE",
            Name = "Free",
            EnrolmentFee = 0m
        };
        var gateway = Gateway(Expiry, "FREE");
        gateway.Failures["update"] = KohaFailure.Unavailable();

        await Assert.ThrowsAsync<KohaFailedException>(() => RenewAsync(gateway, "FREE", 0m, "2027-06-29", [Gold, free]));

        Assert.Equal(["read", "update"], gateway.Calls);
    }

    [Fact]
    public async Task Part_5_with_a_fee_of_0_a_failed_expiration_date_after_the_booking_answers_200_stopped_at_membership()
    {
        var free = Gold with
        {
            Code = "FREE",
            Name = "Free",
            EnrolmentFee = 0m
        };
        var gateway = Gateway(Expiry, "GOLD");
        gateway.Failures["update"] = KohaFailure.Unavailable();

        var result = await RenewAsync(gateway, "FREE", 0m, "2027-06-29", [Gold, free]);

        Assert.Equal((MembershipPayment.None, RenewalStep.Membership), (result.Value!.Payment, result.Value.StoppedAt));
    }

    [Fact]
    public async Task Rule_10_a_patron_of_a_staff_category_is_not_found()
    {
        var gateway = Gateway(Expiry, "STAFF");

        var options = await ListAsync(gateway);
        var renewal = await RenewAsync(gateway, "GOLD", 100m, "2027-06-29");

        Assert.Same(PatronErrorDefinitions.NotFound, options.Error!.Definition);
        Assert.Same(PatronErrorDefinitions.NotFound, renewal.Error!.Definition);
        Assert.Equal(0, gateway.Writes);
    }

    [Fact]
    public async Task Rule_030_9_options_of_a_terminated_patron_start_today_and_carry_the_whole_deposit()
    {
        var gateway = Terminated(Expiry);

        var result = await ListAsync(gateway);

        var today = LibraryCalendars.Today;
        Assert.All(result.Value!.Options, option => Assert.Equal(today, option.Start));
        Assert.Equal([null, today, today, today], result.Value.Options.Select(option => option.TypeChangesOn));
        Assert.Equal([50m, 80m, 30m, 0m], result.Value.Options.Select(option => option.DepositDifference));
        Assert.Equal(0, gateway.Writes);
    }

    [Fact]
    public async Task Rule_030_8_a_terminated_patron_rejoins_today_with_the_new_type_and_the_termination_is_deleted_before_the_payment()
    {
        var gateway = Terminated(Expiry);

        var result = await RenewAsync(gateway, "SILVER", 50m, "2027-06-29");

        Assert.Equal(new RenewalResponse(new DateOnly(2027, 12, 11), null, null, 50m, MembershipPayment.Recorded, null), result.Value);
        Assert.Equal(["read", "charge", "update", "remove", "pay", "save fee"], gateway.Calls);
        Assert.Equal(new MembershipUpdate("SILVER", new DateOnly(2027, 12, 11), LibraryCalendars.Today), gateway.Updated!.Value.Update);
        Assert.Equal([77], gateway.RemovedAttributes);
    }

    [Fact]
    public async Task Rule_030_8_a_terminated_patron_rejoins_with_the_same_type_when_the_fee_is_0()
    {
        var free = Gold with
        {
            EnrolmentFee = 0m
        };
        var gateway = Terminated(Expiry);

        var result = await RenewAsync(gateway, "GOLD", 0m, "2027-06-29", [free]);

        Assert.Equal(new RenewalResponse(new DateOnly(2027, 12, 11), null, null, 0m, MembershipPayment.None, null), result.Value);
        Assert.Equal(["read", "update", "remove", "save fee"], gateway.Calls);
    }

    [Fact]
    public async Task Part_030_5_when_deleting_the_termination_fails_the_renewal_stops_there_and_records_no_payment()
    {
        var gateway = Terminated(Expiry);
        gateway.Failures["remove"] = KohaFailure.Unavailable();

        var result = await RenewAsync(gateway, "GOLD", 100m, "2027-06-29");

        Assert.Equal(new RenewalResponse(new DateOnly(2027, 12, 11), null, null, 100m, MembershipPayment.NotConfirmed, RenewalStep.Termination), result.Value);
        Assert.Equal(["read", "charge", "update", "remove"], gateway.Calls);
    }

    [Fact]
    public async Task Part_030_5_when_the_new_term_fails_for_a_terminated_patron_the_termination_stays()
    {
        var gateway = Terminated(Expiry);
        gateway.Failures["update"] = KohaFailure.Unavailable();

        var result = await RenewAsync(gateway, "GOLD", 100m, "2027-06-29");

        Assert.Equal(RenewalStep.Membership, result.Value!.StoppedAt);
        Assert.Equal(["read", "charge", "update"], gateway.Calls);
    }

    private static FakeMembershipGateway Terminated(DateOnly expiryDate) =>
        new()
        {
            Read = FakeMembershipGateway.Membership(expiryDate, "GOLD", terminationId: 77)
        };

    [Fact]
    public async Task Brief_038_step_13_a_finished_renewal_is_announced_with_its_fee_and_expiration_date()
    {
        var notices = new RecordingPatronNoticeGateway();

        await RenewAsync(Gateway(Expiry, "GOLD"), "GOLD", 100m, "2027-06-29", notices: notices);

        Assert.Equal(
            new PatronNotice.MembershipRenewed(PatronId.TryCreate(42, out var patronId) ? patronId : throw new InvalidOperationException(), 100m, new DateOnly(2028, 6, 28), RejoiningDeposit: null),
            Assert.Single(Assert.Single(notices.Actions)));
    }

    [Fact]
    public async Task Brief_038_step_13_a_terminated_patron_who_rejoins_is_told_of_the_whole_deposit_of_the_new_type()
    {
        var notices = new RecordingPatronNoticeGateway();

        await RenewAsync(Terminated(Expiry), "SILVER", 50m, "2027-06-29", notices: notices);

        Assert.Equal(
            new PatronNotice.MembershipRenewed(PatronId.TryCreate(42, out var patronId) ? patronId : throw new InvalidOperationException(), 50m, new DateOnly(2027, 12, 11), RejoiningDeposit: 30m),
            Assert.Single(Assert.Single(notices.Actions)));
    }

    [Fact]
    public async Task Brief_038_step_13_a_renewal_that_stopped_half_way_sends_no_notice()
    {
        var gateway = Gateway(Expiry, "GOLD");
        gateway.Failures["pay"] = KohaFailure.Unavailable();
        var notices = new RecordingPatronNoticeGateway();

        await RenewAsync(gateway, "GOLD", 100m, "2027-06-29", notices: notices);

        Assert.Empty(notices.Actions);
    }

    [Fact]
    public async Task Rule_11_a_renewal_with_the_same_type_replaces_the_fee_paid_after_the_payment()
    {
        var gateway = Gateway(Expiry, "GOLD", paidFee: new StoredPaidFee(501, new PaidFee("GOLD", 80m)));

        await RenewAsync(gateway, "GOLD", 100m, "2027-06-29");

        Assert.Equal(["read", "charge", "update", "pay", "remove", "save fee"], gateway.Calls);
        Assert.Equal([501], gateway.RemovedAttributes);
        Assert.Equal(new PaidFee("GOLD", 100m), gateway.SavedFee);
    }

    [Fact]
    public async Task Rule_11_a_renewal_that_books_a_type_saves_the_booked_type_and_its_fee()
    {
        var gateway = Gateway(Expiry, "GOLD", paidFee: new StoredPaidFee(501, new PaidFee("GOLD", 100m)));

        await RenewAsync(gateway, "SILVER", 50m, "2027-06-29");

        Assert.Equal(["read", "charge", "book", "update", "pay", "remove", "save fee"], gateway.Calls);
        Assert.Equal(new PaidFee("SILVER", 50m), gateway.SavedFee);
    }

    [Fact]
    public async Task Rule_11_an_expired_membership_saves_the_type_that_it_takes_at_once()
    {
        var gateway = Gateway(new DateOnly(2026, 12, 1), "GOLD");

        await RenewAsync(gateway, "MONTH", 10m, "2026-12-01");

        Assert.Equal(new PaidFee("MONTH", 10m), gateway.SavedFee);
    }

    [Fact]
    public async Task Rule_11_a_renewal_without_a_fee_saves_the_fee_0()
    {
        var free = Gold with
        {
            Code = "FREE",
            Name = "Free",
            EnrolmentFee = 0m
        };
        var gateway = Gateway(Expiry, "FREE");

        await RenewAsync(gateway, "FREE", 0m, "2027-06-29", [free]);

        Assert.Equal(["read", "update", "save fee"], gateway.Calls);
        Assert.Equal(new PaidFee("FREE", 0m), gateway.SavedFee);
    }

    [Fact]
    public async Task Rule_11_a_terminated_patron_who_rejoins_replaces_the_fee_paid_after_the_payment()
    {
        var gateway = new FakeMembershipGateway
        {
            Read = FakeMembershipGateway.Membership(Expiry, terminationId: 77, paidFee: new StoredPaidFee(501, new PaidFee("GOLD", 100m)))
        };

        await RenewAsync(gateway, "SILVER", 50m, "2027-06-29");

        Assert.Equal(["read", "charge", "update", "remove", "pay", "remove", "save fee"], gateway.Calls);
        Assert.Equal([77, 501], gateway.RemovedAttributes);
        Assert.Equal(new PaidFee("SILVER", 50m), gateway.SavedFee);
    }

    [Theory]
    [InlineData("remove", null)]
    [InlineData("save fee", "GOLD")]
    public async Task Rule_11_a_failed_save_changes_neither_the_answer_nor_the_notice(string failed, string? savedType)
    {
        var gateway = Gateway(Expiry, "GOLD", paidFee: new StoredPaidFee(501, new PaidFee("GOLD", 80m)));
        gateway.Failures[failed] = KohaFailure.Unavailable();
        var notices = new RecordingPatronNoticeGateway();

        var result = await RenewAsync(gateway, "GOLD", 100m, "2027-06-29", notices: notices);

        Assert.Equal(new RenewalResponse(new DateOnly(2028, 6, 28), null, null, 100m, MembershipPayment.Recorded, null), result.Value);
        Assert.Single(notices.Actions);
        // When the old entry could not be deleted, no new one is added beside it.
        Assert.Equal(savedType, gateway.SavedFee?.PatronTypeId);
    }

    [Theory]
    [InlineData("book")]
    [InlineData("update")]
    [InlineData("pay")]
    public async Task Rule_11_and_part_5_a_renewal_that_stopped_half_way_leaves_the_fee_paid_unchanged(string failed)
    {
        var gateway = Gateway(Expiry, "GOLD", paidFee: new StoredPaidFee(501, new PaidFee("GOLD", 100m)));
        gateway.Failures[failed] = KohaFailure.Unavailable();

        await RenewAsync(gateway, "SILVER", 50m, "2027-06-29");

        Assert.Empty(gateway.RemovedAttributes);
        Assert.Null(gateway.SavedFee);
    }

    private static FakeMembershipGateway Gateway(DateOnly expiryDate, string categoryCode, StoredBooking? booking = null, StoredPaidFee? paidFee = null) =>
        new()
        {
            Read = FakeMembershipGateway.Membership(expiryDate, categoryCode, booking, paidFee: paidFee)
        };

    private static Task<ApplicationResult<RenewalOptionsResponse>> ListAsync(FakeMembershipGateway gateway) =>
        new ListRenewalOptionsUseCase(new MembershipReader(new FakeListPatronCategoriesGateway(All), gateway), LibraryCalendars.On())
            .ExecuteAsync(new MembershipOptionsRequest("42"), TestContext.Current.CancellationToken);

    private static Task<ApplicationResult<RenewalResponse>> RenewAsync(
        FakeMembershipGateway gateway,
        string patronTypeId,
        decimal amount,
        string expiryDate,
        PatronCategory[]? types = null,
        RecordingPatronNoticeGateway? notices = null) =>
        new RenewMembershipUseCase(
                new MembershipReader(new FakeListPatronCategoriesGateway(types ?? All), gateway),
                gateway,
                new PaidFeeSaving(gateway),
                notices ?? new RecordingPatronNoticeGateway(),
                LibraryCalendars.On())
            .ExecuteAsync(new ChangeMembershipRequest("42", patronTypeId, amount, expiryDate), TestContext.Current.CancellationToken);
}
