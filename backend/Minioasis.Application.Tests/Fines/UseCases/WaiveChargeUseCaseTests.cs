using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Notices.Models;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Fines.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Minioasis.Application.Tests.Shared.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Fines.UseCases;

public sealed class WaiveChargeUseCaseTests
{
    private const string Reason = "The book was checked in on time.";

    [Fact]
    public async Task Rule_5_reads_the_charge_then_the_account_and_sends_one_waiver_of_the_amount_owed()
    {
        var account = new FakePatronAccountGateway { Charge = Charge(owed: 1.25m) };

        var result = await ExecuteAsync(account, "42", "153");

        Assert.True(result.IsSuccess);
        Assert.Equal(["charge", "account", "waive"], account.Calls);
        Assert.Equal(153, account.LastChargeId!.Value);
        Assert.Equal(1.25m, account.WrittenAmount);
        Assert.Equal(Reason, account.WaiverReason);
    }

    public static TheoryData<string, string> AcceptedReasons => new()
    {
        { "x", "x" },
        { "  The book was checked in on time.\n", "The book was checked in on time." },
        { $" {new string('a', 200)} ", new string('a', 200) },
    };

    [Theory]
    [MemberData(nameof(AcceptedReasons))]
    public async Task Rule_5_the_waiver_carries_the_trimmed_reason_of_1_to_200_characters(string reason, string sent)
    {
        var account = new FakePatronAccountGateway { Charge = Charge(owed: 1.25m) };

        var result = await ExecuteAsync(account, "42", "153", reason: reason);

        Assert.True(result.IsSuccess);
        Assert.Equal(sent, account.WaiverReason);
    }

    public static TheoryData<string?> RefusedReasons => [null, "", " \t\n", new string('a', 201)];

    [Theory]
    [MemberData(nameof(RefusedReasons))]
    public async Task Rules_2_and_5_a_reason_that_is_missing_empty_or_too_long_is_refused_without_koha(string? reason)
    {
        var account = new FakePatronAccountGateway();

        // A staff patron would answer "not found", so this also shows that the reason is checked before the patron.
        var result = await ExecuteAsync(account, "42", "153", staff: true, reason: reason);

        AssertError(result, RequestErrorDefinitions.InvalidRequest);
        Assert.Empty(account.Calls);
    }

    [Fact]
    public async Task Rule_5_a_part_paid_charge_is_waived_for_what_it_still_owes_not_its_full_amount()
    {
        var account = new FakePatronAccountGateway
        {
            Charge = FakePatronAccountGateway.ChargeOf("OVERDUE", 5m, 1.75m),
        };

        var result = await ExecuteAsync(account, "42", "153");

        Assert.True(result.IsSuccess);
        Assert.Equal(1.75m, account.WrittenAmount);
    }

    [Fact]
    public async Task Rule_037_3_the_fine_of_a_book_still_on_loan_is_refused_after_the_checks_of_rule_022_2_and_nothing_is_written()
    {
        var account = new FakePatronAccountGateway
        {
            Charge = FakePatronAccountGateway.GrowingFineOf(4m, 4m, id: 153, checkoutId: 71),
        };

        var result = await ExecuteAsync(account, "42", "153");

        AssertError(result, FineErrorDefinitions.BookNotReturned);
        Assert.Equal(["charge", "account"], account.Calls);
    }

    [Fact]
    public async Task Rule_037_3_unapplied_credit_is_refused_before_the_fine_of_a_book_still_on_loan()
    {
        var account = new FakePatronAccountGateway
        {
            Charge = FakePatronAccountGateway.GrowingFineOf(4m, 4m, id: 153, checkoutId: 71),
            Account = Credit(0.5m),
        };

        var result = await ExecuteAsync(account, "42", "153");

        AssertError(result, FineErrorDefinitions.UnappliedCredit);
    }

    [Fact]
    public async Task Rule_037_3_a_settled_fine_of_a_book_still_on_loan_is_already_settled()
    {
        var account = new FakePatronAccountGateway
        {
            Charge = FakePatronAccountGateway.GrowingFineOf(4m, 0m, id: 153, checkoutId: 71),
        };

        var result = await ExecuteAsync(account, "42", "153");

        AssertError(result, FineErrorDefinitions.AlreadySettled);
    }

    [Theory]
    [InlineData("UNRETURNED", null)]
    [InlineData("RETURNED", 71)]
    [InlineData(null, 71)]
    public async Task Rule_037_2_an_overdue_fine_without_a_loan_or_whose_book_is_returned_is_waived(string? status, int? checkoutId)
    {
        var account = new FakePatronAccountGateway
        {
            Charge =
                FakePatronAccountGateway.ChargeOf("OVERDUE", 4m, 4m, status: status, checkoutId: checkoutId),
        };

        var result = await ExecuteAsync(account, "42", "153");

        Assert.True(result.IsSuccess);
        Assert.Equal(1, account.Writes);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("01")]
    [InlineData("2147483648")]
    public async Task An_invalid_charge_number_is_refused_without_koha(string? chargeId)
    {
        var account = new FakePatronAccountGateway();

        var result = await ExecuteAsync(account, "42", chargeId);

        AssertError(result, FineErrorDefinitions.InvalidIdentifier);
        Assert.Empty(account.Calls);
    }

    [Fact]
    public async Task Rule_5_a_charge_that_koha_does_not_find_for_the_patron_is_not_found_and_nothing_is_written()
    {
        var account = new FakePatronAccountGateway
        {
            Charge = null,
            Account = Credit(0.5m),
        };

        var result = await ExecuteAsync(account, "42", "153");

        AssertError(result, FineErrorDefinitions.ChargeNotFound);
        Assert.Equal(["charge"], account.Calls);
    }

    [Fact]
    public async Task Rule_5_a_settled_charge_is_refused_without_a_write()
    {
        var account = new FakePatronAccountGateway { Charge = Charge(owed: 0m) };

        var result = await ExecuteAsync(account, "42", "153");

        AssertError(result, FineErrorDefinitions.AlreadySettled);
        Assert.Equal(0, account.Writes);
    }

    [Fact]
    public async Task Rules_2_and_3_unapplied_credit_is_refused_before_the_settled_charge()
    {
        var account = new FakePatronAccountGateway { Charge = Charge(owed: 0m), Account = Credit(2m) };

        var result = await ExecuteAsync(account, "42", "153");

        AssertError(result, FineErrorDefinitions.UnappliedCredit);
        Assert.Equal("2.00", result.Error!.Metadata["amount"]);
        Assert.Equal(0, account.Writes);
    }

    [Fact]
    public async Task Rule_1_a_staff_patron_is_not_found_before_the_charge_is_read()
    {
        var account = new FakePatronAccountGateway();

        var result = await ExecuteAsync(account, "42", "153", staff: true);

        AssertError(result, PatronErrorDefinitions.NotFound);
        Assert.Empty(account.Calls);
    }

    private static AccountCharge Charge(decimal owed) =>
        FakePatronAccountGateway.ChargeOf("OVERDUE", 1.25m, owed);

    [Fact]
    public async Task Part_022_5_a_failed_waiver_reaches_the_caller()
    {
        var account = new FakePatronAccountGateway { Charge = Charge(owed: 1.25m) };
        account.FailWrites(KohaFailure.Unavailable());

        await Assert.ThrowsAsync<KohaFailedException>(() => ExecuteAsync(account, "42", "153"));

        Assert.Equal(1, account.Writes);
    }

    private static PatronAccount Credit(decimal credit) =>
        FakePatronAccountGateway.AccountOf(1.25m, credit);

    [Fact]
    public async Task Brief_038_step_13_the_patron_is_told_of_the_waiver_with_the_kind_of_charge_and_what_it_still_owed()
    {
        var notices = new RecordingPatronNoticeGateway();

        await ExecuteAsync(
            new FakePatronAccountGateway { Charge = FakePatronAccountGateway.ChargeOf("OVERDUE", 5m, 1.75m) }, "42", "153", notices: notices);

        Assert.Equal(new PatronNotice.ChargeWaived(PatronId.TryCreate(42, out var patronId) ? patronId : throw new InvalidOperationException(), "1043", "overdue", 1.75m), Assert.Single(Assert.Single(notices.Actions)));
    }

    [Fact]
    public async Task Brief_038_part_5_when_koha_fails_at_the_waiver_no_notice_is_sent()
    {
        var account = new FakePatronAccountGateway { Charge = Charge(owed: 1.25m) };
        account.FailWrites(KohaFailure.Unavailable());
        var notices = new RecordingPatronNoticeGateway();

        await Assert.ThrowsAsync<KohaFailedException>(() => ExecuteAsync(account, "42", "153", notices: notices));

        Assert.Equal(1, account.Writes);
        Assert.Empty(notices.Actions);
    }

    [Fact]
    public async Task Brief_038_step_13_a_refused_waiver_sends_no_notice()
    {
        var notices = new RecordingPatronNoticeGateway();

        await ExecuteAsync(new FakePatronAccountGateway { Charge = Charge(owed: 0m) }, "42", "153", notices: notices);

        Assert.Empty(notices.Actions);
    }

    private static void AssertError(ApplicationResult<FinesRecordedResponse> result, ApplicationErrorDefinition expected)
    {
        Assert.False(result.IsSuccess);
        Assert.Equal(expected, result.Error!.Definition);
    }

    private static Task<ApplicationResult<FinesRecordedResponse>> ExecuteAsync(
        FakePatronAccountGateway account,
        string id,
        string? chargeId,
        bool staff = false,
        RecordingPatronNoticeGateway? notices = null,
        string? reason = Reason) =>
        new WaiveChargeUseCase(
            new FinesPatronReader(FinesPatrons.Patron(staff ? "S" : "M3"), FinesPatrons.Categories()),
            account,
            notices ?? new RecordingPatronNoticeGateway())
            .ExecuteAsync(new WaiveChargeRequest(id, chargeId, reason), TestContext.Current.CancellationToken);
}
