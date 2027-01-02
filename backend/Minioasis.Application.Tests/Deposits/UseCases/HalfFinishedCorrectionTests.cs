using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Tests.Deposits.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Deposits.UseCases;

/// <summary>
/// Every state in which a correction can stop half-way, every late write that Koha can record after the backend stopped
/// waiting for it, and what "Finish" and "Correct" then do (brief 061, rule 5 and part 5). The patron has the type GOLD,
/// whose deposit is 50. Each case shows the deposit held, what is owed, and the totals of the page "Money", so that
/// no money is recorded twice.
/// </summary>
public sealed class HalfFinishedCorrectionTests
{
    private const WriteFault Refused = WriteFault.Refused, Lost = WriteFault.AnswerLost, NotApplied = WriteFault.CreditNotApplied;

    private readonly InMemoryKoha koha = new();
    private readonly StaffAtTheDesk staff;

    public HalfFinishedCorrectionTests()
    {
        staff = new StaffAtTheDesk(koha);
    }

    /// <summary>
    /// A hand-back, a donation, or a kept deposit of 30 is corrected, and one of the two writes of rule 4 fails. The
    /// deposit held ends at 80 in every case, and staff then hand back the 30 that are too much for the type.
    /// </summary>
    [Theory]
    [InlineData("DEPOSIT_OUT", "OUT_REVERSED", "DEPOSIT", Refused, "Correct again, Hand back 30.00")]
    [InlineData("DEPOSIT_OUT", "OUT_REVERSED", "DEPOSIT", Lost, "Finish, Hand back 30.00")]
    [InlineData("DEPOSIT_OUT", "OUT_REVERSED", "OUT_REVERSED", Refused, "Finish, Hand back 30.00")]
    [InlineData("DEPOSIT_OUT", "OUT_REVERSED", "OUT_REVERSED", Lost, "Hand back 30.00")]
    [InlineData("DEPOSIT_OUT", "OUT_REVERSED", "OUT_REVERSED", NotApplied, "Maintainer applies the credit, Hand back 30.00")]
    [InlineData("DONATION", "DONATION_REVERSED", "DEPOSIT", Lost, "Finish, Hand back 30.00")]
    [InlineData("DONATION", "DONATION_REVERSED", "DONATION_REVERSED", Refused, "Finish, Hand back 30.00")]
    [InlineData("DEPOSIT_KEPT", "KEPT_REVERSED", "DEPOSIT", Lost, "Finish, Hand back 30.00")]
    [InlineData("DEPOSIT_KEPT", "KEPT_REVERSED", "KEPT_REVERSED", Refused, "Finish, Hand back 30.00")]
    public async Task Rules_4_and_5_the_correction_of_a_settled_entry(string debitType, string creditType, string write, WriteFault fault, string next)
    {
        var wrong = SettledOf30(debitType);
        koha.Faults[write] = fault;
        await Assert.ThrowsAsync<KohaFailedException>(() => staff.CorrectChargeAsync(wrong, "Not true"));

        List<string> done = [];
        if (fault == Refused && write == "DEPOSIT")
        {
            // Nothing was written, so staff press Correct again.
            Assert.Null(await staff.CorrectChargeAsync(wrong, "Not true"));
            done.Add("Correct again");
        }
        else
        {
            Assert.Equal(fault == NotApplied ? "fines.unapplied_credit" : next[0] == 'F' ? "deposits.unfinished" : "fines.not_correctable", await staff.CorrectChargeAsync(wrong));
            Assert.Equal(0m, (await staff.FinesTabAsync()).Deposit.Unpaid);
            Assert.DoesNotContain(wrong, await staff.CorrectableChargesAsync());
        }

        done.Add(await staff.FollowTheFinesTabAsync());

        Assert.Equal(next, string.Join(", ", done));
        Assert.Equal(["DEPOSIT 30.00 [" + Note(wrong, "Not true") + "]", creditType + " 30.00 [" + Note(wrong, "Not true") + "]"], koha.Entries.Skip(3).Take(2));
        Assert.Equal((50m, 0m, 0m), (koha.Totals.Held, koha.Totals.Owed, koha.Totals.Unapplied));
        var money = await staff.MoneyAsync();
        Assert.Equal((30m, 0m, 0m), (money.HandedBack, money.Donated, money.Kept));
        Assert.Equal(50m, money.DepositsHeld);
    }

    /// <summary>A correction with one write is recorded or not, and a repeat after a lost answer writes nothing (part 5).</summary>
    [Theory]
    [InlineData("DEPOSIT", "FROM_DEPOSIT")]
    [InlineData("DEPOSIT_OUT", "OUT_REVERSED")]
    [InlineData("DONATION", "DONATION_REVERSED")]
    [InlineData("DEPOSIT_KEPT", "KEPT_REVERSED")]
    public async Task Part_5_the_correction_of_a_charge_with_one_write(string debitType, string creditType)
    {
        koha.HoldDeposit(50m);
        var wrong = koha.Charge(debitType, 30m);
        koha.Faults[creditType] = Refused;
        await Assert.ThrowsAsync<KohaFailedException>(() => staff.CorrectChargeAsync(wrong));
        Assert.Empty(koha.Writes);

        koha.Faults[creditType] = Lost;
        await Assert.ThrowsAsync<KohaFailedException>(() => staff.CorrectChargeAsync(wrong));
        Assert.Equal("fines.not_correctable", await staff.CorrectChargeAsync(wrong));

        Assert.Equal([creditType + " 30.00"], koha.Writes);
        Assert.Equal("", await staff.FollowTheFinesTabAsync());
        Assert.Equal((50m, 0m), (koha.Totals.Held, koha.Totals.Owed));
        var money = await staff.MoneyAsync();
        Assert.Equal((0m, 0m, 0m, 50m), (money.HandedBack, money.Donated, money.Kept, money.DepositsHeld));
    }

    [Theory]
    [InlineData("PAYMENT", "PAYMENT_REVERSED")]
    [InlineData("WRITEOFF", "WAIVER_REVERSED")]
    public async Task Part_5_the_correction_of_a_payment_or_a_waiver(string creditType, string debitType)
    {
        var wrong = koha.RecordCredit(creditType, 4m, [koha.Charge("OVERDUE", 4m)]);
        koha.Faults[debitType] = Refused;
        await Assert.ThrowsAsync<KohaFailedException>(() => staff.CorrectCreditAsync(wrong));
        Assert.Empty(koha.Writes);

        koha.Faults[debitType] = Lost;
        await Assert.ThrowsAsync<KohaFailedException>(() => staff.CorrectCreditAsync(wrong));
        Assert.Equal("fines.correction_changed", await staff.CorrectCreditAsync(wrong, 4m, shown: 4m));

        Assert.Equal([debitType + " 4.00"], koha.Writes);
        Assert.Equal(4m, koha.Totals.Owed);
    }

    /// <summary>
    /// Koha recorded the first charge of a correction twice. Only one of the two gives the deposit back, and the other
    /// one gets a FROM_DEPOSIT credit (rule 5). <paramref name="late"/> says when the second charge arrived: after the
    /// correction was complete, or before "Finish".
    /// </summary>
    [Theory]
    [InlineData("DEPOSIT_OUT", "OUT_REVERSED", true)]
    [InlineData("DEPOSIT_OUT", "OUT_REVERSED", false)]
    [InlineData("DONATION", "DONATION_REVERSED", true)]
    [InlineData("DONATION", "DONATION_REVERSED", false)]
    [InlineData("DEPOSIT_KEPT", "KEPT_REVERSED", true)]
    [InlineData("DEPOSIT_KEPT", "KEPT_REVERSED", false)]
    public async Task Rule_5_a_correction_charge_recorded_twice_gives_the_deposit_back_once(string debitType, string creditType, bool late)
    {
        var wrong = SettledOf30(debitType);
        if (late)
        {
            Assert.Null(await staff.CorrectChargeAsync(wrong));
            koha.Charge("DEPOSIT", 30m, Note(wrong));
        }
        else
        {
            koha.Charge("DEPOSIT", 30m, Note(wrong));
            koha.Charge("DEPOSIT", 30m, Note(wrong));
        }

        var tab = await staff.FinesTabAsync();
        Assert.Equal((true, 0m), (tab.Deposit.Unfinished, tab.Deposit.Unpaid));

        Assert.True((await staff.FinishAsync()).IsSuccess);

        Assert.Equal([creditType + " 30.00", "FROM_DEPOSIT 30.00"], koha.Writes.Where(write => write[..7] != "DEPOSIT"));
        Assert.Equal(2, koha.Entries.Count(entry => entry.StartsWith("DEPOSIT 30.00 [", StringComparison.Ordinal)));
        Assert.Equal($"FROM_DEPOSIT 30.00 [{Note(wrong)}]", koha.Entries[^1]);
        Assert.Equal((80m, 0m, 0m), (koha.Totals.Held, koha.Totals.Owed, koha.Totals.Unapplied));
        Assert.Equal(80m, (await staff.MoneyAsync()).DepositsHeld);
        Assert.Equal("Hand back 30.00", await staff.FollowTheFinesTabAsync());
    }

    /// <summary>"Finish" itself fails at each of its writes, and the next press adds only what is still missing.</summary>
    [Theory]
    [InlineData("OUT_REVERSED", Refused, "Finish, Hand back 20.00")]
    [InlineData("OUT_REVERSED", Lost, "Finish, Hand back 20.00")]
    [InlineData("OUT_REVERSED", NotApplied, "Maintainer applies the credit, Finish, Hand back 20.00")]
    [InlineData("FROM_DEPOSIT", Refused, "Finish, Hand back 20.00")]
    [InlineData("FROM_DEPOSIT", Lost, "Finish, Hand back 20.00")]
    public async Task Rule_5_finishing_a_correction_recorded_twice_together_with_a_late_hand_back(string write, WriteFault fault, string next)
    {
        var wrong = SettledOf30("DEPOSIT_OUT");
        koha.Charge("DEPOSIT", 30m, Note(wrong));
        koha.Charge("DEPOSIT", 30m, Note(wrong));
        koha.Charge("DEPOSIT_OUT", 10m);
        koha.Faults[write] = fault;

        Assert.Equal("Finish fails, " + next, await staff.FollowTheFinesTabAsync());

        // 80 were collected, 30 were handed back and corrected, 10 were handed back late, and 20 at the end.
        Assert.Equal((50m, 0m, 0m), (koha.Totals.Held, koha.Totals.Owed, koha.Totals.Unapplied));
        Assert.Equal(30m, (await staff.MoneyAsync()).HandedBack);
    }

    /// <summary>Two entries were corrected, and the first charges of both corrections were recorded late.</summary>
    [Fact]
    public async Task Rule_5_two_unfinished_corrections_are_finished_with_the_credit_of_each()
    {
        koha.HoldDeposit(100m);
        var handedBack = koha.Charge("DEPOSIT_OUT", 20m);
        var donated = koha.Charge("DONATION", 30m);
        koha.RecordCredit("FROM_DEPOSIT", 50m, [handedBack, donated]);
        koha.Charge("DEPOSIT", 30m, Note(donated));
        koha.Charge("DEPOSIT", 20m, Note(handedBack));

        Assert.True((await staff.FinishAsync()).IsSuccess);

        Assert.Equal(["DONATION_REVERSED 30.00", "OUT_REVERSED 20.00"], koha.Writes);
        Assert.Equal((100m, 0m, 0m), (koha.Totals.Held, koha.Totals.Owed, koha.Totals.Unapplied));
    }

    /// <summary>
    /// The deposit that an unfinished correction gives back does not count yet, because the waiting hand-back may be the
    /// one that was recorded twice. Nothing is written until staff correct it.
    /// </summary>
    [Fact]
    public async Task Rule_5_a_waiting_charge_above_the_deposit_held_is_refused_before_the_correction_is_finished()
    {
        var wrong = SettledOf30("DEPOSIT_OUT");
        koha.Charge("DEPOSIT", 30m, Note(wrong));
        var waiting = koha.Charge("DEPOSIT_OUT", 50.01m);

        Assert.Equal("deposits.cannot_finish", (await staff.FinishAsync()).Error?.Definition.Code);
        Assert.Empty(koha.Writes);

        Assert.Null(await staff.CorrectChargeAsync(waiting));
        Assert.Equal("Finish, Hand back 30.00", await staff.FollowTheFinesTabAsync());
        Assert.Equal((50m, 0m), (koha.Totals.Held, koha.Totals.Owed));
    }

    /// <summary>
    /// The patron was terminated after the correction failed, and Koha then recorded its first charge. The termination
    /// moved the whole deposit, so the correction must not give a deposit again.
    /// </summary>
    [Fact]
    public async Task Rule_5_the_late_charge_of_a_correction_after_a_termination_cannot_be_finished_and_nothing_is_written()
    {
        var wrong = SettledOf30("DEPOSIT_OUT");
        Assert.True((await staff.TerminateAsync("deposit_withdrawn")).IsSuccess);
        koha.Charge("DEPOSIT", 30m, Note(wrong));
        var writes = koha.Writes.Count;

        Assert.Equal("deposits.cannot_finish", (await staff.FinishAsync()).Error?.Definition.Code);
        Assert.Empty(await staff.CorrectableChargesAsync());
        Assert.Equal(writes, koha.Writes.Count);
    }

    /// <summary>
    /// The correction was complete before the termination, so its late second charge is settled from the deposit, and
    /// the termination is then finished when the deposit is still held.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Rule_5_the_late_second_charge_of_a_complete_correction_after_a_termination_is_settled(bool stopped)
    {
        var wrong = SettledOf30("DEPOSIT_OUT");
        Assert.Null(await staff.CorrectChargeAsync(wrong));
        if (stopped)
        {
            koha.Faults["DEPOSIT_OUT"] = Refused;
        }

        Assert.Equal(stopped, (await staff.TerminateAsync("deposit_withdrawn")).Value!.StoppedAt is not null);
        koha.Charge("DEPOSIT", 30m, Note(wrong));

        Assert.Equal("Finish", await staff.FollowTheFinesTabAsync());

        Assert.Equal((0m, 0m, 0m), (koha.Totals.Held, koha.Totals.Owed, koha.Totals.Unapplied));
        Assert.Equal(80m, (await staff.MoneyAsync()).HandedBack);
    }

    /// <summary>The entry that the note names was edited in Koha, so Minioasis cannot know which credit is missing.</summary>
    [Theory]
    [InlineData("OVERDUE")]
    [InlineData("DEPOSIT")]
    [InlineData(null)]
    public async Task Rule_5_a_correction_of_an_entry_that_cannot_be_reversed_is_an_invalid_answer_of_koha_and_nothing_is_written(string? debitType)
    {
        koha.HoldDeposit(50m);
        koha.Charge("DEPOSIT_OUT", 10m);
        koha.Charge("DEPOSIT", 30m, Note(debitType is null ? 9999 : koha.Charge(debitType, 30m)));

        Assert.Equal("koha.invalid_response", (await staff.FinishAsync()).Error?.Definition.Code);
        Assert.Empty(koha.Writes);
    }

    /// <summary>
    /// A hand-back, a donation, or a kept deposit that Koha recorded a second time after the backend stopped waiting, and
    /// that the deposit held does not cover (part 5, "A late write"). Staff correct one of the two.
    /// </summary>
    [Theory]
    [InlineData("deposit_withdrawn", "DEPOSIT_OUT")]
    [InlineData("deposit_donated", "DONATION")]
    [InlineData("rules_broken", "DEPOSIT_KEPT")]
    public async Task Part_5_a_second_entry_of_a_termination_is_put_right_with_correct(string reason, string debitType)
    {
        koha.HoldDeposit(50m);
        Assert.Null((await staff.TerminateAsync(reason, reason == "deposit_donated" ? 50m : null, reason == "rules_broken" ? "Damaged a book" : null)).Value!.StoppedAt);
        var late = koha.Charge(debitType, 50m);
        Assert.Equal("deposits.cannot_finish", (await staff.FinishAsync()).Error?.Definition.Code);

        Assert.Equal([late], await staff.CorrectableChargesAsync());
        Assert.Null(await staff.CorrectChargeAsync(late));

        Assert.Equal("", await staff.FollowTheFinesTabAsync());
        AssertOnlyOnce(await staff.MoneyAsync());
        Assert.Equal((0m, 0m, 0m), (koha.Totals.Held, koha.Totals.Owed, koha.Totals.Unapplied));
    }

    /// <summary>As above, but both entries wait, because the late one arrived before "Finish": staff correct one, and finish the other.</summary>
    [Theory]
    [InlineData("deposit_withdrawn", "DEPOSIT_OUT")]
    [InlineData("deposit_donated", "DONATION")]
    [InlineData("rules_broken", "DEPOSIT_KEPT")]
    public async Task Part_5_two_entries_of_a_termination_that_both_wait_are_put_right_with_correct_and_finish(string reason, string debitType)
    {
        koha.HoldDeposit(50m);
        koha.Faults["FROM_DEPOSIT"] = Refused;
        Assert.NotNull((await staff.TerminateAsync(reason, reason == "deposit_donated" ? 50m : null, reason == "rules_broken" ? "Damaged a book" : null)).Value!.StoppedAt);
        koha.Charge(debitType, 50m);
        Assert.Equal("deposits.cannot_finish", (await staff.FinishAsync()).Error?.Definition.Code);

        var waiting = await staff.CorrectableChargesAsync();
        Assert.Equal(2, waiting.Count);
        Assert.Null(await staff.CorrectChargeAsync(waiting[0]));

        Assert.Equal("Finish", await staff.FollowTheFinesTabAsync());
        AssertOnlyOnce(await staff.MoneyAsync());
        Assert.Equal((0m, 0m, 0m), (koha.Totals.Held, koha.Totals.Owed, koha.Totals.Unapplied));
    }

    /// <summary>
    /// A terminated patron whose hand-back waits is unfinished, and its correction leaves the deposit held. "Finish"
    /// then records the termination's hand-back, so the deposit never stays with the library by mistake.
    /// </summary>
    [Fact]
    public async Task A_corrected_hand_back_of_a_termination_that_still_holds_the_deposit_is_recorded_again_by_finish()
    {
        koha.HoldDeposit(50m);
        koha.Faults["FROM_DEPOSIT"] = Refused;
        await staff.TerminateAsync("deposit_withdrawn");

        Assert.Null(await staff.CorrectChargeAsync(koha.Newest("DEPOSIT_OUT")));

        Assert.True((await staff.FinesTabAsync()).Deposit.Unfinished);
        Assert.Equal("Finish", await staff.FollowTheFinesTabAsync());
        Assert.Equal((0m, 0m, 0m), (koha.Totals.Held, koha.Totals.Owed, koha.Totals.Unapplied));
        Assert.Equal(50m, (await staff.MoneyAsync()).HandedBack);
    }

    /// <summary>
    /// An earlier hand-back of 30 was recorded late and waits while the termination has to move 50. The entries grow to
    /// what is moved, so that the credit settles nothing else and leaves no unapplied credit.
    /// </summary>
    [Theory]
    [InlineData("deposit_withdrawn", "DEPOSIT_OUT", "DEPOSIT_OUT 20.00")]
    [InlineData("deposit_donated", "DONATION", "DONATION 20.00")]
    [InlineData("rules_broken", "DEPOSIT_KEPT", "DEPOSIT_KEPT 20.00")]
    public async Task A_waiting_entry_smaller_than_the_deposit_held_gets_the_difference_and_an_unpaid_deposit_stays_owed(
        string reason,
        string debitType,
        string added)
    {
        koha.HoldDeposit(50m);
        koha.Faults[InMemoryKoha.Terminated] = Lost;
        await Assert.ThrowsAsync<KohaFailedException>(
            () => staff.TerminateAsync(reason, reason == "deposit_donated" ? 50m : null, reason == "rules_broken" ? "Damaged a book" : null));
        var unpaid = koha.Charge("DEPOSIT", 30m);
        koha.Charge(debitType, 30m);

        Assert.True((await staff.FinishAsync()).IsSuccess);

        Assert.Equal([InMemoryKoha.Terminated, added, "FROM_DEPOSIT 50.00"], koha.Writes);
        Assert.Equal((0m, 30m, 0m), (koha.Totals.Held, koha.Totals.Owed, koha.Totals.Unapplied));
        Assert.Null(await staff.CorrectChargeAsync(unpaid));
        Assert.Equal((0m, 0m, 0m), (koha.Totals.Held, koha.Totals.Owed, koha.Totals.Unapplied));
        Assert.Equal("", await staff.FollowTheFinesTabAsync());
    }

    /// <summary>A second unpaid deposit, which the maintainer had to repair before brief 061 (part 5, "A late write").</summary>
    [Fact]
    public async Task Part_5_a_second_unpaid_deposit_is_put_right_with_correct()
    {
        koha.Charge("DEPOSIT", 50m);
        var second = koha.Charge("DEPOSIT", 50m);

        Assert.Null(await staff.CorrectChargeAsync(second));

        Assert.Equal("Pay 50.00", await staff.FollowTheFinesTabAsync());
        Assert.Equal((50m, 0m, 0m), (koha.Totals.Held, koha.Totals.Owed, koha.Totals.Unapplied));
        var money = await staff.MoneyAsync();
        Assert.Equal((50m, 50m), (money.Received, money.DepositsHeld));
    }

    /// <summary>
    /// A payment of 30 was recorded twice when nothing else was owed. The correction makes the cash and the balance
    /// right, and the maintainer then applies the credit to the new charge (part 5).
    /// </summary>
    [Fact]
    public async Task Part_5_a_payment_recorded_twice_leaves_unapplied_credit_until_the_maintainer_applies_it()
    {
        koha.RecordCredit("PAYMENT", 30m, [koha.Charge("OVERDUE", 30m)]);
        var second = koha.RecordCredit("PAYMENT", 30m, []);
        Assert.Equal(30m, koha.Totals.Unapplied);

        Assert.Null(await staff.CorrectCreditAsync(second));

        Assert.Equal((30m, 30m), (koha.Totals.Owed, koha.Totals.Unapplied));
        Assert.Equal(30m, (await staff.MoneyAsync()).Received);
        koha.ApplyCreditsToTheOldestCharges();
        Assert.Equal((0m, 0m), (koha.Totals.Owed, koha.Totals.Unapplied));
    }

    /// <summary>
    /// Part 2, step 9, and rule 6: staff give back money that the patron should not have paid, and waive the new charge. An
    /// older fine of the same amount stays owed, which shows that the waiver names the new charge: a credit that named none
    /// would settle the older one.
    /// </summary>
    [Fact]
    public async Task Step_9_and_rule_6_a_reversed_payment_is_waived_and_the_waiver_settles_only_that_charge()
    {
        var payment = koha.RecordCredit("PAYMENT", 4m, [koha.Charge("OVERDUE", 4m)]);
        koha.Charge("OVERDUE", 4m);
        Assert.Null(await staff.CorrectCreditAsync(payment));

        Assert.Null((await staff.WaiveAsync("PAYMENT_REVERSED")).Error?.Definition.Code);

        Assert.Equal(["PAYMENT_REVERSED 4.00", "WRITEOFF 4.00"], koha.Writes);
        Assert.Equal(
            [("overdue", 4m), ("payment_reversed", 0m), ("overdue", 0m)],
            (await staff.ChargesAsync()).Select(charge => (charge.Kind, charge.Owed)));
        Assert.Equal(0m, koha.Totals.Unapplied);
        var money = await staff.MoneyAsync();
        Assert.Equal((0m, 4m), (money.Received, money.Waived));
    }

    /// <summary>Part 2, step 10, and rule 6: staff undo a correction by paying or waiving its charge, or by handing back again.</summary>
    [Fact]
    public async Task Step_10_a_correction_is_undone()
    {
        koha.HoldDeposit(80m);
        var payment = koha.RecordCredit("PAYMENT", 4m, [koha.Charge("OVERDUE", 4m)]);
        var waiver = koha.RecordCredit("WRITEOFF", 2m, [koha.Charge("OVERDUE", 2m)]);
        Assert.True((await staff.SettleAsync(-30m)).IsSuccess);
        Assert.Null(await staff.CorrectCreditAsync(payment));
        Assert.Null(await staff.CorrectCreditAsync(waiver));
        Assert.Null(await staff.CorrectChargeAsync(koha.Newest("DEPOSIT_OUT")));
        Assert.Equal(6m, (await staff.FinesTabAsync()).Payable);

        Assert.True((await staff.WaiveAsync("WAIVER_REVERSED")).IsSuccess);

        Assert.Equal("Pay 4.00, Hand back 30.00", await staff.FollowTheFinesTabAsync());
        var money = await staff.MoneyAsync();
        Assert.Equal((4m, 30m, 2m, 50m), (money.Received, money.HandedBack, money.Waived, money.DepositsHeld));
    }

    private static string Note(int id, string reason = "Wrong") => $"Corrects entry {id}: {reason}";

    private static void AssertOnlyOnce(Application.Money.Responses.MoneyTotalsResponse money) =>
        Assert.Equal((50m, 0m), (money.HandedBack + money.Donated + money.Kept, money.DepositsHeld));

    /// <summary>The patron paid a deposit of 80, and 30 of it left with an entry of the type given, so 50 are held.</summary>
    private int SettledOf30(string debitType)
    {
        koha.HoldDeposit(80m);
        var id = koha.Charge(debitType, 30m);
        koha.RecordCredit("FROM_DEPOSIT", 30m, [id]);
        return id;
    }
}
