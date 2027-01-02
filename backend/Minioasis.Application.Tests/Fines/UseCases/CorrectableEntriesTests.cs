using Minioasis.Application.Deposits.UseCases;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Tests.Deposits.TestDoubles;
using Minioasis.Application.Tests.Fines.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Fines.UseCases;

/// <summary>
/// The fields <c>correctable</c> of the two tables of the Fines tab (brief 061, rules 1 and 2, and part 3): "Correct" is
/// shown exactly on the entries that the two corrections accept.
/// </summary>
public sealed class CorrectableEntriesTests
{
    private readonly InMemoryKoha koha = new();
    private readonly StaffAtTheDesk staff;

    public CorrectableEntriesTests()
    {
        staff = new StaffAtTheDesk(koha);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Rule_1_settled_deposit_entries_of_a_patron_who_is_not_terminated_and_wholly_unpaid_deposits_are_correctable(bool terminated)
    {
        koha.HoldDeposit(300m);
        List<int> settled = [Settled("DEPOSIT_OUT"), Settled("DONATION"), Settled("DEPOSIT_KEPT")];
        var corrected = Settled("DEPOSIT_OUT");
        Assert.Null(await staff.CorrectChargeAsync(corrected));
        var partlyPaid = koha.Charge("DEPOSIT", 50m);
        koha.RecordCredit("PAYMENT", 0.01m, [partlyPaid]);
        var unpaid = koha.Charge("DEPOSIT", 50m);
        koha.Charge("OVERDUE", 4m);
        koha.Charge("PAYMENT_REVERSED", 4m, "Corrects entry 9999: Wrong");
        koha.Termination = terminated ? new PatronTermination(new DateOnly(2026, 11, 1), TerminationReason.DepositWithdrawn) : null;

        Assert.Equal(terminated ? [unpaid] : [.. settled, unpaid], await staff.CorrectableChargesAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Rule_1_a_charge_that_waits_for_its_whole_credit_is_correctable_also_for_a_terminated_patron(bool terminated)
    {
        koha.HoldDeposit(100m);
        List<int> waiting = [koha.Charge("DEPOSIT_OUT", 10m), koha.Charge("DONATION", 10m), koha.Charge("DEPOSIT_KEPT", 10m)];
        var partly = koha.Charge("DEPOSIT_OUT", 10m);
        koha.RecordCredit("FROM_DEPOSIT", 4m, [partly]);
        koha.Charge("DEPOSIT", 10m, "Corrects entry 9999: Wrong");
        koha.Termination = terminated ? new PatronTermination(new DateOnly(2026, 11, 1), TerminationReason.DepositWithdrawn) : null;

        Assert.Equal(waiting, await staff.CorrectableChargesAsync());
    }

    /// <summary>
    /// The rule of the list is the rule of the write: each entry on which the tab shows "Correct" is accepted, and every
    /// other one is refused.
    /// </summary>
    [Fact]
    public async Task Rule_1_every_charge_is_accepted_exactly_when_it_is_shown_as_correctable()
    {
        string[] types = ["DEPOSIT", "DEPOSIT_OUT", "DONATION", "DEPOSIT_KEPT", "OVERDUE", "PAYMENT_REVERSED", "WAIVER_REVERSED"];
        foreach (var (type, settled) in types.SelectMany(type => new[] { (type, true), (type, false) }))
        {
            var account = new InMemoryKoha();
            account.HoldDeposit(100m);
            var id = account.Charge(type, 10m);
            if (settled)
            {
                account.RecordCredit(type is "DEPOSIT" or "OVERDUE" or "PAYMENT_REVERSED" or "WAIVER_REVERSED" ? "PAYMENT" : "FROM_DEPOSIT", 10m, [id]);
            }

            var desk = new StaffAtTheDesk(account);
            var shown = (await desk.CorrectableChargesAsync()).Contains(id);
            Assert.Equal((type, settled, shown ? null : "fines.not_correctable"), (type, settled, await desk.CorrectChargeAsync(id)));
            Assert.DoesNotContain(id, await desk.CorrectableChargesAsync());
        }
    }

    /// <summary>"Corrects entry 15: " names entry 15 only, not 1, 5, or 150 (rule 2).</summary>
    [Fact]
    public async Task Rule_2_a_correction_names_one_entry_by_its_whole_number()
    {
        var account = new FakePatronAccountGateway
        {
            Credits = new(4, [CreditOf(1), CreditOf(5), CreditOf(15), CreditOf(150)]),
            DepositCharges = [FakePatronAccountGateway.ChargeOf("PAYMENT_REVERSED", 10m, 0m, id: 200) with { Note = "Corrects entry 15: Corrects entry 1: 5" }],
        };

        Assert.Equal([30m, 30m, 20m, 30m], await CorrectableAsync(account));
    }

    [Theory]
    [InlineData("Corrects entry 15:")]
    [InlineData("corrects entry 15: Wrong")]
    [InlineData(" Corrects entry 15: Wrong")]
    [InlineData("See: Corrects entry 15: Wrong")]
    [InlineData("Corrects entry 99999999999999999999: Wrong")]
    [InlineData(null)]
    public async Task Rule_2_a_note_that_does_not_begin_as_the_note_of_a_correction_names_no_entry(string? note)
    {
        var account = new FakePatronAccountGateway
        {
            Credits = new(1, [CreditOf(15)]),
            DepositCharges = [FakePatronAccountGateway.ChargeOf("PAYMENT_REVERSED", 10m, 0m, id: 200) with { Note = note }],
        };

        Assert.Equal([30m], await CorrectableAsync(account));
    }

    /// <summary>
    /// Staff type the reason of a waiver and the broken rule of a kept deposit, and only the types of rule 2 are read for
    /// corrections, also when the gateway returned more.
    /// </summary>
    [Fact]
    public async Task Rule_2_a_typed_reason_that_begins_as_the_note_of_a_correction_does_not_count()
    {
        koha.HoldDeposit(100m);
        var fine = koha.Charge("OVERDUE", 4m);
        var payment = koha.RecordCredit("PAYMENT", 4m, [fine]);
        var handedBack = Settled("DEPOSIT_OUT");
        koha.RecordCredit("WRITEOFF", 1m, [koha.Charge("OVERDUE", 1m)], Note(payment));
        koha.RecordCredit("WRITEOFF", 1m, [koha.Charge("OVERDUE", 1m)], Note(handedBack));
        Settled("DEPOSIT_KEPT", Note(payment));
        Settled("DEPOSIT_KEPT", Note(handedBack));
        Settled("DONATION", Note(handedBack));

        Assert.Contains(handedBack, await staff.CorrectableChargesAsync());
        Assert.Equal(4m, (await staff.CreditsAsync()).Single(credit => credit.Kind == "payment").Correctable);
        Assert.Null(await staff.CorrectChargeAsync(handedBack));
        Assert.Null(await staff.CorrectCreditAsync(payment));
    }

    /// <summary>Each type of rule 2 counts as a correction of the entry that it names.</summary>
    [Theory]
    [InlineData("DEPOSIT", true)]
    [InlineData("PAYMENT_REVERSED", true)]
    [InlineData("WAIVER_REVERSED", true)]
    [InlineData("FROM_DEPOSIT", false)]
    [InlineData("OUT_REVERSED", false)]
    [InlineData("DONATION_REVERSED", false)]
    [InlineData("KEPT_REVERSED", false)]
    public async Task Rule_2_every_type_of_a_correcting_entry_makes_the_entry_corrected(string type, bool isCharge)
    {
        koha.HoldDeposit(100m);
        var handedBack = Settled("DEPOSIT_OUT");
        if (isCharge)
        {
            koha.RecordCredit("PAYMENT", 10m, [koha.Charge(type, 10m, Note(handedBack))]);
        }
        else
        {
            koha.RecordCredit(type, 10m, [koha.Charge("OVERDUE", 10m)], Note(handedBack));
        }

        Assert.DoesNotContain(handedBack, await staff.CorrectableChargesAsync());
        Assert.Equal("fines.not_correctable", await staff.CorrectChargeAsync(handedBack));
    }

    /// <summary>The list shows one entry per page, so the correction stands on another page than the entry.</summary>
    [Fact]
    public async Task A_correction_outside_the_page_counts()
    {
        koha.HoldDeposit(100m);
        var handedBack = Settled("DEPOSIT_OUT");
        var payment = koha.RecordCredit("PAYMENT", 4m, [koha.Charge("OVERDUE", 4m)]);
        Assert.Null(await staff.CorrectChargeAsync(handedBack));
        Assert.Null(await staff.CorrectCreditAsync(payment, 1m));
        Assert.Equal(1m, koha.Totals.Owed);

        var patrons = new FinesPatronReader(koha, FinesPatrons.Categories());
        List<(string, bool)> charges = [];
        List<(string, decimal)> credits = [];
        for (var page = 1; page <= 6; page++)
        {
            var number = $"{page}";
            charges.AddRange((await new ListPatronChargesUseCase(patrons, koha, new DepositReader(koha))
                .ExecuteAsync(new ListPatronChargesRequest("42", number, "1"), TestContext.Current.CancellationToken)).Value!.Charges.Select(charge => (charge.Id, charge.Correctable)));
            credits.AddRange((await new ListPatronCreditsUseCase(patrons, koha, new DepositReader(koha))
                .ExecuteAsync(new ListPatronCreditsRequest("42", number, "1"), TestContext.Current.CancellationToken)).Value!.Credits.Select(credit => (credit.Id, credit.Correctable)));
        }

        Assert.Contains(($"{handedBack}", false), charges);
        Assert.Contains(($"{payment}", 3m), credits);
    }

    private static AccountCredit CreditOf(int id) =>
        new(id, new DateTimeOffset(2026, 12, 11, 10, 0, 0, TimeSpan.FromHours(8)), "PAYMENT", 30m, Note: null);

    private static string Note(int id) => $"Corrects entry {id}: Wrong";

    private static async Task<IReadOnlyList<decimal>> CorrectableAsync(FakePatronAccountGateway account) =>
        [
            .. (await new ListPatronCreditsUseCase(new FinesPatronReader(FinesPatrons.Patron(), FinesPatrons.Categories()), account, new DepositReader(account))
                .ExecuteAsync(new ListPatronCreditsRequest("42", "1", "20"), TestContext.Current.CancellationToken)).Value!.Credits.Select(credit => credit.Correctable),
        ];

    /// <summary>A charge of 10 that took its amount out of the deposit.</summary>
    private int Settled(string debitType, string? note = null)
    {
        var id = koha.Charge(debitType, 10m, note);
        koha.RecordCredit("FROM_DEPOSIT", 10m, [id]);
        return id;
    }
}
