using Minioasis.Application.Deposits.Requests;
using Minioasis.Application.Deposits.UseCases;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Memberships.Requests;
using Minioasis.Application.Memberships.UseCases;
using Minioasis.Application.Money.Requests;
using Minioasis.Application.Money.UseCases;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Loans.TestDoubles;
using Minioasis.Application.Tests.Memberships.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Minioasis.Application.Tests.Reservations.TestDoubles;
using Minioasis.Application.Tests.Shared.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Deposits.TestDoubles;

/// <summary>
/// Runs the real use cases on <see cref="InMemoryKoha"/> with the values that the screens show at that moment, so a
/// test follows what staff do after an action stopped half-way (brief 060, parts 2 and 5).
/// </summary>
internal sealed class StaffAtTheDesk(InMemoryKoha koha)
{
    private const string PatronNumber = "42";

    private readonly DepositReader deposits = new(koha);
    private readonly DepositWithdrawal withdrawal = new(koha);
    private readonly FakeListPatronCategoriesGateway categories = new(MembershipTypes.All);

    public RecordingPatronNoticeGateway Notices { get; } = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private FinesPatronReader Patrons => new(koha, categories);

    private MembershipReader Memberships => new(categories, koha);

    public Task<ApplicationResult<AddPatronResponse>> AddPatronAsync(string patronTypeId) =>
        new AddPatronUseCase(categories, koha, koha, LibraryCalendars.On())
            .ExecuteAsync(PatronRequests.With(nameof(AddPatronRequest.PatronTypeId), patronTypeId), Cancellation);

    public async Task<ApplicationResult<Application.Memberships.Responses.UpgradeResponse>> UpgradeAsync(string patronTypeId)
    {
        var options = await new ListUpgradeOptionsUseCase(Memberships, deposits, LibraryCalendars.On())
            .ExecuteAsync(new MembershipOptionsRequest(PatronNumber), Cancellation);

        // A terminated patron is offered no upgrade, but a client can still ask for one.
        var shown = options.Value!.Options.SingleOrDefault(option => option.PatronTypeId == patronTypeId);
        return await new UpgradeMembershipUseCase(
                Memberships, koha, koha, deposits, new MembershipSettlement(koha, withdrawal), new PaidFeeSaving(koha), Notices, LibraryCalendars.On())
            .ExecuteAsync(Change(patronTypeId, shown?.Amount ?? 0m, shown?.DepositDifference ?? 0m), Cancellation);
    }

    public async Task<ApplicationResult<Application.Memberships.Responses.RenewalResponse>> RenewAsync(string patronTypeId)
    {
        var options = await new ListRenewalOptionsUseCase(Memberships, deposits, LibraryCalendars.On())
            .ExecuteAsync(new MembershipOptionsRequest(PatronNumber), Cancellation);
        var shown = options.Value!.Options.Single(option => option.PatronTypeId == patronTypeId);
        return await new RenewMembershipUseCase(
                Memberships, koha, koha, deposits, new MembershipSettlement(koha, withdrawal), new PaidFeeSaving(koha), Notices, LibraryCalendars.On())
            .ExecuteAsync(Change(patronTypeId, shown.Fee, shown.DepositDifference), Cancellation);
    }

    public async Task<ApplicationResult<TerminationResponse>> TerminateAsync(string reason, decimal? donated = null, string? explanation = null)
    {
        var shown = await FinesTabAsync();
        return await new TerminatePatronUseCase(
                Patrons, new FakeListPatronLoansGateway([]), new FakeListPatronReservationsGateway([]), koha, deposits, withdrawal, koha, Notices, LibraryCalendars.On())
            .ExecuteAsync(new TerminatePatronRequest(PatronNumber, reason, shown.Owed, shown.Deposit.Held, donated, explanation), Cancellation);
    }

    public Task<ApplicationResult<Application.Fines.Responses.FinesRecordedResponse>> SettleAsync(decimal difference) =>
        new SettleDepositUseCase(Patrons, koha, deposits, withdrawal)
            .ExecuteAsync(new SettleDepositRequest(PatronNumber, difference), Cancellation);

    public Task<ApplicationResult<Application.Fines.Responses.FinesRecordedResponse>> FinishAsync() =>
        new FinishDepositUseCase(Patrons, koha, deposits, withdrawal)
            .ExecuteAsync(new FinishDepositRequest(PatronNumber), Cancellation);

    public Task<ApplicationResult<Application.Fines.Responses.FinesRecordedResponse>> PayAsync(decimal amount) =>
        new PayFinesUseCase(Patrons, koha, deposits, Notices).ExecuteAsync(new PayFinesRequest(PatronNumber, amount), Cancellation);

    public async Task<ApplicationResult<Application.Fines.Responses.FinesRecordedResponse>> WaiveAsync(string debitType)
    {
        var charge = (await koha.ReadAccountAsync(null!, Cancellation)).OwedCharges.Single(owed => owed.DebitType == debitType);
        return await new WaiveChargeUseCase(Patrons, koha, deposits, Notices)
            .ExecuteAsync(new WaiveChargeRequest(PatronNumber, FormattableString.Invariant($"{charge.Id}"), "The action failed."), Cancellation);
    }

    public async Task<Application.Fines.Responses.PatronFinesResponse> FinesTabAsync() =>
        (await new GetPatronFinesUseCase(Patrons, koha, deposits).ExecuteAsync(new GetPatronFinesRequest(PatronNumber), Cancellation)).Value!;

    /// <summary>Presses "Correct" on the charge, and returns the code of the refusal, or <c>null</c>.</summary>
    public async Task<string?> CorrectChargeAsync(int chargeId, string reason = "Wrong") =>
        (await new CorrectChargeUseCase(Patrons, koha, deposits)
            .ExecuteAsync(new CorrectChargeRequest(PatronNumber, FormattableString.Invariant($"{chargeId}"), reason), Cancellation)).Error?.Definition.Code;

    /// <summary>
    /// Presses "Correct" on the payment or the waiver with what the tab shows as correctable, for that whole amount unless
    /// <paramref name="amount"/> is given, and returns the code of the refusal, or <c>null</c>.
    /// </summary>
    public async Task<string?> CorrectCreditAsync(int creditId, decimal? amount = null, decimal? shown = null, string reason = "Wrong")
    {
        shown ??= (await CreditsAsync()).Single(credit => credit.Id == FormattableString.Invariant($"{creditId}")).Correctable;
        return (await new CorrectCreditUseCase(Patrons, koha, deposits)
            .ExecuteAsync(
                new CorrectCreditRequest(PatronNumber, FormattableString.Invariant($"{creditId}"), reason, amount ?? shown, shown), Cancellation)).Error?.Definition.Code;
    }

    /// <summary>The table "Charges" of the Fines tab.</summary>
    public async Task<IReadOnlyList<Application.Fines.Responses.ChargeResponse>> ChargesAsync() =>
        (await new ListPatronChargesUseCase(Patrons, koha, deposits).ExecuteAsync(new ListPatronChargesRequest(PatronNumber, "1", "100"), Cancellation)).Value!.Charges;

    /// <summary>The numbers of the charges on which the Fines tab shows "Correct".</summary>
    public async Task<IReadOnlyList<int>> CorrectableChargesAsync() =>
        [.. (await ChargesAsync()).Where(charge => charge.Correctable).Select(charge => int.Parse(charge.Id, System.Globalization.CultureInfo.InvariantCulture)).Order()];

    /// <summary>The table "Payments and waivers" of the Fines tab.</summary>
    public async Task<IReadOnlyList<Application.Fines.Responses.CreditResponse>> CreditsAsync() =>
        (await new ListPatronCreditsUseCase(Patrons, koha, deposits).ExecuteAsync(new ListPatronCreditsRequest(PatronNumber, "1", "100"), Cancellation)).Value!.Credits;

    /// <summary>The totals of the page "Money" for all days.</summary>
    public async Task<Application.Money.Responses.MoneyTotalsResponse> MoneyAsync() =>
        (await new SearchMoneyUseCase(koha, LibraryCalendars.On())
            .ExecuteAsync(new SearchMoneyRequest("0001-01-01", "9999-12-31", 1, 20), Cancellation)).Value!.Totals;

    /// <summary>
    /// Presses, one after the other, the button that the Fines tab offers (part 2, step 2) until it offers none, and
    /// returns the buttons pressed, such as <c>Finish, Pay 12.50</c>. Koha refusing or losing a press is an entry of
    /// its own, and staff then press again what the tab offers. <paramref name="pay"/> is false for fines that are to
    /// stay owed.
    /// </summary>
    public async Task<string> FollowTheFinesTabAsync(bool pay = true)
    {
        List<string> pressed = [];
        while (true)
        {
            Assert.True(pressed.Count < 10, $"The Fines tab never comes to rest: {string.Join(", ", pressed)}");
            var tab = await FinesTabAsync();
            if (tab.UnappliedCredit > 0m)
            {
                // The tab hides every button, and the backend refuses each of them.
                Assert.Equal("fines.unapplied_credit", (await FinishAsync()).Error!.Definition.Code);
                Assert.Equal("fines.unapplied_credit", (await SettleAsync(1m)).Error!.Definition.Code);
                Assert.Equal("fines.unapplied_credit", (await PayAsync(1m)).Error!.Definition.Code);
                koha.ApplyCredits();
                pressed.Add("Maintainer applies the credit");
            }
            else if (tab.Deposit.Unfinished)
            {
                Assert.Equal("deposits.unfinished", (await SettleAsync(1m)).Error!.Definition.Code);
                Assert.Equal("deposits.unfinished", (await PayAsync(1m)).Error!.Definition.Code);
                pressed.Add(await PressAsync("Finish", FinishAsync));
            }
            else if (pay && tab.Payable > 0m)
            {
                pressed.Add(await PressAsync(FormattableString.Invariant($"Pay {tab.Payable:0.00}"), () => PayAsync(tab.Payable)));
            }
            else if (tab.Deposit.Unpaid == 0m && koha.Termination is null && tab.Deposit.Due - tab.Deposit.Held is not 0m and var difference)
            {
                pressed.Add(await PressAsync(
                    FormattableString.Invariant($"{(difference > 0m ? "Collect" : "Hand back")} {Math.Abs(difference):0.00}"), () => SettleAsync(difference)));
            }
            else
            {
                Assert.Equal("deposits.nothing_to_finish", (await FinishAsync()).Error!.Definition.Code);
                return string.Join(", ", pressed);
            }
        }
    }

    private static async Task<string> PressAsync(
        string button,
        Func<Task<ApplicationResult<Application.Fines.Responses.FinesRecordedResponse>>> press)
    {
        try
        {
            var result = await press();
            Assert.True(result.IsSuccess, $"{button} was refused: {result.Error?.Definition.Code}");
            return button;
        }
        catch (Application.Shared.Errors.KohaFailedException)
        {
            return $"{button} fails";
        }
    }

    private ChangeMembershipRequest Change(string patronTypeId, decimal amount, decimal depositDifference) =>
        new(PatronNumber, patronTypeId, amount, depositDifference, koha.ExpiryDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
}
