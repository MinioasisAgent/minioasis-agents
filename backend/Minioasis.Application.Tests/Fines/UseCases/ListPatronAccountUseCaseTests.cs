using Minioasis.Application.Deposits.UseCases;
using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Fines.TestDoubles;
using System.Globalization;
using Xunit;

namespace Minioasis.Application.Tests.Fines.UseCases;

/// <summary><c>listPatronCharges</c> and <c>listPatronCredits</c> (brief 022, steps 8 and 9, and rule 8).</summary>
public sealed class ListPatronAccountUseCaseTests
{
    [Theory]
    [InlineData("OVERDUE", "overdue")]
    [InlineData("LOST", "lost")]
    [InlineData("ACCOUNT", "enrolment")]
    [InlineData("ACCOUNT_RENEW", "membership_renewal")]
    [InlineData("UPGRADE", "membership_upgrade")]
    [InlineData("PROCESSING", "processing")]
    [InlineData("RENT", "rental")]
    [InlineData("RENT_DAILY_RENEW", "rental")]
    [InlineData("DEPOSIT", "deposit_collected")]
    [InlineData("DEPOSIT_OUT", "deposit_handed_back")]
    [InlineData("DONATION", "donation")]
    [InlineData("DEPOSIT_KEPT", "deposit_kept")]
    [InlineData("PAYMENT_REVERSED", "payment_reversed")]
    [InlineData("WAIVER_REVERSED", "waiver_reversed")]
    [InlineData("MANUAL", "other")]
    [InlineData(null, "other")]
    public async Task Rule_8_maps_each_debit_type_to_its_kind(string? debitType, string kind)
    {
        var account = new FakePatronAccountGateway
        {
            Charges = new ListedPage<AccountCharge>(
                31,
                [FakePatronAccountGateway.ChargeOf(debitType, 1.505m, 0.004m, itemId: 232) with { TitleId = 233, Title = "The Little Prince", Barcode = "MO-0001" }]),
        };

        var result = await ListChargesAsync(account, "2", "10");

        Assert.Equal(31, result.Value!.Total);
        var charge = Assert.Single(result.Value.Charges);
        Assert.Equal(
            ("153", kind, "232", "233", "The Little Prince", "MO-0001", 1.51m, 0m),
            (charge.Id, charge.Kind, charge.ItemId, charge.TitleId, charge.Title, charge.Barcode, charge.Amount, charge.Owed));
        Assert.Equal(DateTimeOffset.Parse("2026-12-11T10:08:42+08:00", CultureInfo.InvariantCulture), charge.Date);
        Assert.Equal((2, 10), (account.LastPage!.Number, account.LastPage.Size));
    }

    [Theory]
    [InlineData("UNRETURNED", 71, true)]
    [InlineData("UNRETURNED", null, false)]
    [InlineData("RETURNED", 71, false)]
    [InlineData(null, null, false)]
    public async Task Rule_037_2_a_charge_is_still_on_loan_exactly_when_its_status_is_unreturned_and_it_names_a_loan(
        string? status,
        int? checkoutId,
        bool stillOnLoan)
    {
        var account = new FakePatronAccountGateway
        {
            Charges = new ListedPage<AccountCharge>(
                1,
                [FakePatronAccountGateway.ChargeOf("OVERDUE", 4m, 4m, status: status, checkoutId: checkoutId)]),
        };

        var result = await ListChargesAsync(account, "1", "20");

        Assert.Equal(stillOnLoan, Assert.Single(result.Value!.Charges).StillOnLoan);
    }

    [Theory]
    [InlineData("UPGRADE", "185 days left: 76.03 \u2212 50.68", "185 days left: 76.03 \u2212 50.68")]
    [InlineData("DEPOSIT_KEPT", " Damaged a book\n", "Damaged a book")]
    [InlineData("UPGRADE", " ", null)]
    [InlineData("DEPOSIT_KEPT", null, null)]
    [InlineData("PAYMENT_REVERSED", "Corrects entry 15: Recorded twice", "Corrects entry 15: Recorded twice")]
    [InlineData("WAIVER_REVERSED", "Corrects entry 15: Wrong patron", "Corrects entry 15: Wrong patron")]
    [InlineData("DEPOSIT", "Corrects entry 15: Not handed back", "Corrects entry 15: Not handed back")]
    [InlineData("DEPOSIT_OUT", "Corrects entry 15: Typed in Koha", null)]
    [InlineData("DEPOSIT", "A note typed in Koha", null)]
    [InlineData("OVERDUE", "A note typed in Koha", null)]
    [InlineData(null, "A note typed in Koha", null)]
    public async Task Briefs_060_and_061_part_3_the_note_is_that_of_an_upgrade_a_kept_deposit_or_a_correction_and_null_for_every_other_charge(
        string? debitType,
        string? stored,
        string? note)
    {
        var account = new FakePatronAccountGateway
        {
            Charges = new ListedPage<AccountCharge>(1, [FakePatronAccountGateway.ChargeOf(debitType, 4m, 4m) with { Note = stored }]),
        };

        var result = await ListChargesAsync(account, "1", "20");

        Assert.Equal(note, Assert.Single(result.Value!.Charges).Note);
    }

    [Fact]
    public async Task Rule_9_each_charge_carries_the_loan_it_comes_from_or_none()
    {
        var loan = new ChargeLoan(
            DateTimeOffset.Parse("2026-11-20T09:00:00+08:00", CultureInfo.InvariantCulture),
            DateTimeOffset.Parse("2026-12-04T23:59:00+08:00", CultureInfo.InvariantCulture),
            null);
        var account = new FakePatronAccountGateway
        {
            Charges = new ListedPage<AccountCharge>(
                2,
                [
                    FakePatronAccountGateway.ChargeOf("OVERDUE", 1.5m, 1.5m, id: 153, itemId: 232) with { Loan = loan },
                    FakePatronAccountGateway.ChargeOf("ACCOUNT", 10m, 0m, id: 154),
                ]),
        };

        var result = await ListChargesAsync(account, "1", "20");

        Assert.Equal([loan, null], result.Value!.Charges.Select(charge => charge.Loan));
    }

    [Theory]
    [InlineData("PAYMENT", "payment")]
    [InlineData("WRITEOFF", "waiver")]
    [InlineData("FORGIVEN", "waiver")]
    [InlineData("FROM_DEPOSIT", "from_deposit")]
    [InlineData("DEPOSIT_OPENING", "opening_deposit")]
    [InlineData("OUT_REVERSED", "hand_back_reversed")]
    [InlineData("DONATION_REVERSED", "donation_reversed")]
    [InlineData("KEPT_REVERSED", "deposit_kept_reversed")]
    [InlineData("CREDIT", "other")]
    public async Task Rule_8_maps_each_credit_type_to_its_kind(string creditType, string kind)
    {
        var account = new FakePatronAccountGateway
        {
            Credits = new ListedPage<AccountCredit>(
                1,
                [new AccountCredit(160, DateTimeOffset.Parse("2026-12-11T10:09:30+08:00", CultureInfo.InvariantCulture), creditType, 4.5m, Note: null)]),
        };

        var result = await new ListPatronCreditsUseCase(Patrons(), account, new DepositReader(account))
            .ExecuteAsync(new ListPatronCreditsRequest("42", "1", "20"), TestContext.Current.CancellationToken);

        var credit = Assert.Single(result.Value!.Credits);
        Assert.Equal(("160", kind, 4.5m), (credit.Id, credit.Kind, credit.Amount));
    }

    [Theory]
    [InlineData("WRITEOFF", " Checked in on time.\n", "Checked in on time.")]
    [InlineData("FORGIVEN", "Forgiven in Koha", "Forgiven in Koha")]
    [InlineData("WRITEOFF", "", null)]
    [InlineData("WRITEOFF", "  ", null)]
    [InlineData("WRITEOFF", null, null)]
    [InlineData("OUT_REVERSED", "Corrects entry 15: Not handed back", "Corrects entry 15: Not handed back")]
    [InlineData("DONATION_REVERSED", "Corrects entry 15: Wrong", "Corrects entry 15: Wrong")]
    [InlineData("KEPT_REVERSED", "Corrects entry 15: Wrong", "Corrects entry 15: Wrong")]
    [InlineData("FROM_DEPOSIT", "Corrects entry 15: Recorded twice", "Corrects entry 15: Recorded twice")]
    [InlineData("FROM_DEPOSIT", "A note typed in Koha", null)]
    [InlineData("PAYMENT", "A note typed in Koha", null)]
    [InlineData("CREDIT", "A note typed in Koha", null)]
    public async Task Rule_8_and_brief_061_part_3_the_reason_is_the_trimmed_note_of_a_waiver_or_a_correction_and_null_for_every_other_credit(
        string creditType,
        string? note,
        string? reason)
    {
        var account = new FakePatronAccountGateway
        {
            Credits = new ListedPage<AccountCredit>(
                1,
                [new AccountCredit(160, DateTimeOffset.Parse("2026-12-11T10:09:30+08:00", CultureInfo.InvariantCulture), creditType, 4.5m, note)]),
        };

        var result = await new ListPatronCreditsUseCase(Patrons(), account, new DepositReader(account))
            .ExecuteAsync(new ListPatronCreditsRequest("42", "1", "20"), TestContext.Current.CancellationToken);

        Assert.Equal(reason, Assert.Single(result.Value!.Credits).Reason);
    }

    [Theory]
    [InlineData(null, "20")]
    [InlineData("0", "20")]
    [InlineData("1", "101")]
    [InlineData("1", "x")]
    public async Task An_invalid_page_is_refused_without_koha(string? page, string? pageSize)
    {
        var account = new FakePatronAccountGateway();

        var charges = await ListChargesAsync(account, page, pageSize);
        var credits = await new ListPatronCreditsUseCase(Patrons(), account, new DepositReader(account))
            .ExecuteAsync(new ListPatronCreditsRequest("42", page, pageSize), TestContext.Current.CancellationToken);

        Assert.Equal(FineErrorDefinitions.InvalidPage, charges.Error!.Definition);
        Assert.Equal(FineErrorDefinitions.InvalidPage, credits.Error!.Definition);
        Assert.Empty(account.Calls);
    }

    [Fact]
    public async Task Rule_1_a_patron_whom_koha_does_not_hold_is_not_found()
    {
        var account = new FakePatronAccountGateway();

        var result = await new ListPatronChargesUseCase(new FinesPatronReader(FinesPatrons.Missing(), FinesPatrons.Categories()), account, new DepositReader(account))
            .ExecuteAsync(new ListPatronChargesRequest("42", "1", "20"), TestContext.Current.CancellationToken);

        Assert.Equal(PatronErrorDefinitions.NotFound, result.Error!.Definition);
        Assert.Empty(account.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Rule_1_the_credits_of_a_missing_or_staff_patron_are_not_found(bool staff)
    {
        var account = new FakePatronAccountGateway();
        var patrons = new FinesPatronReader(staff ? FinesPatrons.Patron("S") : FinesPatrons.Missing(), FinesPatrons.Categories());

        var result = await new ListPatronCreditsUseCase(patrons, account, new DepositReader(account))
            .ExecuteAsync(new ListPatronCreditsRequest("42", "1", "20"), TestContext.Current.CancellationToken);

        Assert.Equal(PatronErrorDefinitions.NotFound, result.Error!.Definition);
        Assert.Empty(account.Calls);
    }

    private static FinesPatronReader Patrons() => new(FinesPatrons.Patron(), FinesPatrons.Categories());

    private static Task<ApplicationResult<ChargePageResponse>> ListChargesAsync(
        FakePatronAccountGateway account,
        string? page,
        string? pageSize) =>
        new ListPatronChargesUseCase(Patrons(), account, new DepositReader(account))
            .ExecuteAsync(new ListPatronChargesRequest("42", page, pageSize), TestContext.Current.CancellationToken);
}
