using Minioasis.Application.Notices.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Tests.Deposits.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Deposits.UseCases;

/// <summary>
/// Every state in which an action of brief 060 can stop half-way: after each single write is refused, after each single
/// write is recorded although its answer is lost, and after Koha stores a credit without applying it. Each case names
/// what the action answers and what the next actions then do, and shows that the patron ends with the right deposit,
/// nothing unfinished, and no money recorded twice. The type GOLD has the fee 100.00 and the deposit 50, PLAT 150.00
/// and 80, and SILVER 50.00 and 30. Today is 12/12/2026.
/// </summary>
public sealed class HalfFinishedDepositTests
{
    private const WriteFault Refused = WriteFault.Refused, Lost = WriteFault.AnswerLost, NotApplied = WriteFault.CreditNotApplied;

    private const string Error = "error", Maintainer = "Maintainer applies the credit";

    private readonly InMemoryKoha koha = new();
    private readonly StaffAtTheDesk staff;

    public HalfFinishedDepositTests()
    {
        staff = new StaffAtTheDesk(koha);
    }

    [Theory]
    [InlineData(InMemoryKoha.Patron, Refused, Error, "Add the patron again")]
    [InlineData(InMemoryKoha.Patron, Lost, Error, "Pay 150.00, Collect 80.00")]
    [InlineData("DEPOSIT", Refused, "Deposit", "Pay 150.00, Collect 80.00")]
    [InlineData("DEPOSIT", Lost, "Deposit", "Pay 230.00")]
    [InlineData("read owed", Refused, "Payment", "Pay 230.00")]
    [InlineData("PAYMENT", Refused, "Payment", "Pay 230.00")]
    [InlineData("PAYMENT", Lost, "Payment", "")]
    [InlineData("PAYMENT", NotApplied, "Payment", Maintainer)]
    public async Task Adding_a_patron(string write, WriteFault fault, string answer, string next)
    {
        koha.Exists = false;
        koha.Faults[write] = fault;

        Assert.Equal(answer, await AnswerAsync(async () => (await staff.AddPatronAsync("PLAT")).Value!.StoppedAt));

        List<string> done = [];
        if (!koha.Exists)
        {
            Assert.Null(await AnswerAsync(async () => (await staff.AddPatronAsync("PLAT")).Value!.StoppedAt));
            done.Add("Add the patron again");
        }

        await AssertNextAsync(next, done);
        Assert.Equal(new LedgerTotals(Held: 80m, PaidInCash: 230m), koha.Totals);
    }

    [Theory]
    [InlineData("DEPOSIT", Refused, "Collect 20.00")]
    [InlineData("DEPOSIT", Lost, "Pay 20.00")]
    [InlineData("PAYMENT", Refused, "Pay 20.00")]
    [InlineData("PAYMENT", Lost, "")]
    [InlineData("PAYMENT", NotApplied, Maintainer)]
    public async Task Collecting(string write, WriteFault fault, string next)
    {
        koha.HoldDeposit(30m);
        koha.Faults[write] = fault;

        await Assert.ThrowsAsync<KohaFailedException>(() => staff.SettleAsync(20m));

        await AssertNextAsync(next);
        Assert.Equal(new LedgerTotals(Held: 50m, PaidInCash: 20m), koha.Totals);
        Assert.All(staff.Notices.Actions, action => Assert.IsType<PatronNotice.FinesPaid>(Assert.Single(action)));
    }

    [Theory]
    [InlineData("DEPOSIT_OUT", Refused, "Hand back 30.00")]
    [InlineData("DEPOSIT_OUT", Lost, "Finish")]
    [InlineData("FROM_DEPOSIT", Refused, "Finish")]
    [InlineData("FROM_DEPOSIT", Lost, "")]
    [InlineData("FROM_DEPOSIT", NotApplied, Maintainer)]
    public async Task Handing_back_while_a_fine_is_owed_which_stays_owed(string write, WriteFault fault, string next)
    {
        koha.HoldDeposit(80m);
        koha.Charge("OVERDUE", 5m);
        koha.Faults[write] = fault;

        await Assert.ThrowsAsync<KohaFailedException>(() => staff.SettleAsync(-30m));

        Assert.Equal(next, await staff.FollowTheFinesTabAsync(pay: false));
        Assert.Equal(new LedgerTotals(Held: 50m, HandedBack: 30m, Owed: 5m), koha.Totals);
        Assert.Empty(staff.Notices.Actions);
    }

    /// <summary>The upgrade costs 27.40, and its deposit difference is 30.</summary>
    [Theory]
    [InlineData("UPGRADE", Refused, Error, "Upgrade again")]
    [InlineData("UPGRADE", Lost, Error, "Waive, Upgrade again")]
    [InlineData(InMemoryKoha.Membership, Refused, "PatronType", "Waive, Upgrade again")]
    [InlineData("DEPOSIT", Refused, "Deposit", "Pay 27.40, Collect 30.00")]
    [InlineData("DEPOSIT", Lost, "Deposit", "Pay 57.40")]
    [InlineData("PAYMENT", Refused, "Payment", "Pay 57.40")]
    [InlineData("PAYMENT", Lost, "Payment", "")]
    [InlineData("PAYMENT", NotApplied, "Payment", Maintainer)]
    public async Task Upgrading_to_a_higher_deposit(string write, WriteFault fault, string answer, string next)
    {
        koha.HoldDeposit(50m);
        koha.Faults[write] = fault;

        Assert.Equal(answer, await AnswerAsync(async () => (await staff.UpgradeAsync("PLAT")).Value!.StoppedAt));

        List<string> done = [];
        if (koha.PatronTypeId == "GOLD")
        {
            await WaiveAsync("UPGRADE", done);
            Assert.Null(await AnswerAsync(async () => (await staff.UpgradeAsync("PLAT")).Value!.StoppedAt));
            done.Add("Upgrade again");
        }

        await AssertNextAsync(next, done);
        Assert.Equal("PLAT", koha.PatronTypeId);
        Assert.Equal(new LedgerTotals(Held: 80m, PaidInCash: 57.40m), koha.Totals);
    }

    /// <summary>Koha changed the type, so staff only waive the fee (brief 029, part 5), and the deposit is still collected.</summary>
    [Fact]
    public async Task Upgrading_when_the_answer_to_the_new_type_is_lost()
    {
        koha.HoldDeposit(50m);
        koha.Faults[InMemoryKoha.Membership] = Lost;

        Assert.Equal("PatronType", await AnswerAsync(async () => (await staff.UpgradeAsync("PLAT")).Value!.StoppedAt));

        List<string> done = [];
        await WaiveAsync("UPGRADE", done);
        await AssertNextAsync("Waive, Collect 30.00", done);
        Assert.Equal(new LedgerTotals(Held: 80m, PaidInCash: 30m), koha.Totals);
    }

    /// <summary>The renewal books SILVER, costs 50.00, and hands 20 back.</summary>
    [Theory]
    [InlineData("ACCOUNT_RENEW", Refused, Error, "Renew again")]
    [InlineData("ACCOUNT_RENEW", Lost, Error, "Waive, Renew again")]
    [InlineData(InMemoryKoha.NextType, Refused, "NextType", "Waive, Renew again")]
    [InlineData(InMemoryKoha.NextType, Lost, "NextType", "Waive, Renew again")]
    [InlineData(InMemoryKoha.Membership, Refused, "Membership", "Waive, Renew again")]
    [InlineData("PAYMENT", Refused, "Payment", "Pay 50.00, Hand back 20.00")]
    [InlineData("PAYMENT", Lost, "Payment", "Hand back 20.00")]
    [InlineData("PAYMENT", NotApplied, "Payment", $"{Maintainer}, Hand back 20.00")]
    [InlineData("DEPOSIT_OUT", Refused, "Deposit", "Hand back 20.00")]
    [InlineData("DEPOSIT_OUT", Lost, "Deposit", "Finish")]
    [InlineData("FROM_DEPOSIT", Refused, "Deposit", "Finish")]
    [InlineData("FROM_DEPOSIT", Lost, "Deposit", "")]
    [InlineData("FROM_DEPOSIT", NotApplied, "Deposit", Maintainer)]
    public async Task Renewing_to_a_lower_deposit(string write, WriteFault fault, string answer, string next)
    {
        koha.HoldDeposit(50m);
        koha.Faults[write] = fault;
        var before = koha.ExpiryDate;

        Assert.Equal(answer, await AnswerAsync(async () => (await staff.RenewAsync("SILVER")).Value!.StoppedAt));

        List<string> done = [];
        if (koha.ExpiryDate == before)
        {
            await WaiveAsync("ACCOUNT_RENEW", done);
            Assert.Null(await AnswerAsync(async () => (await staff.RenewAsync("SILVER")).Value!.StoppedAt));
            done.Add("Renew again");
        }

        await AssertNextAsync(next, done);
        Assert.Equal(new DateOnly(2028, 6, 28), koha.ExpiryDate);
        Assert.Equal(new LedgerTotals(Held: 30m, PaidInCash: 50m, HandedBack: 20m), koha.Totals);
    }

    [Fact]
    public async Task Renewing_when_the_answer_to_the_new_expiration_date_is_lost()
    {
        koha.HoldDeposit(50m);
        koha.Faults[InMemoryKoha.Membership] = Lost;

        Assert.Equal("Membership", await AnswerAsync(async () => (await staff.RenewAsync("SILVER")).Value!.StoppedAt));

        List<string> done = [];
        await WaiveAsync("ACCOUNT_RENEW", done);
        await AssertNextAsync("Waive, Hand back 20.00", done);
        Assert.Equal(new LedgerTotals(Held: 30m, HandedBack: 20m), koha.Totals);
    }

    /// <summary>The rejoining patron holds nothing, and pays 150.00 and the deposit 80.</summary>
    [Theory]
    [InlineData("ACCOUNT_RENEW", Refused, Error, "Rejoin again")]
    [InlineData("ACCOUNT_RENEW", Lost, Error, "Waive, Rejoin again")]
    [InlineData(InMemoryKoha.Membership, Refused, "Membership", "Waive, Rejoin again")]
    [InlineData(InMemoryKoha.Membership, Lost, "Membership", "Waive, Rejoin again")]
    [InlineData(InMemoryKoha.Rejoined, Refused, "Termination", "Maintainer deletes TERMINATED, Pay 150.00, Collect 80.00")]
    [InlineData(InMemoryKoha.Rejoined, Lost, "Termination", "Pay 150.00, Collect 80.00")]
    [InlineData("DEPOSIT", Refused, "Deposit", "Pay 150.00, Collect 80.00")]
    [InlineData("DEPOSIT", Lost, "Deposit", "Pay 230.00")]
    [InlineData("PAYMENT", Refused, "Payment", "Pay 230.00")]
    [InlineData("PAYMENT", Lost, "Payment", "")]
    [InlineData("PAYMENT", NotApplied, "Payment", Maintainer)]
    public async Task Rejoining(string write, WriteFault fault, string answer, string next)
    {
        koha.Termination = new PatronTermination(new DateOnly(2026, 11, 1), TerminationReason.DepositWithdrawn);
        koha.Faults[write] = fault;

        Assert.Equal(answer, await AnswerAsync(async () => (await staff.RenewAsync("PLAT")).Value!.StoppedAt));

        List<string> done = [];
        if (answer == "Termination" && koha.Termination is not null)
        {
            koha.DeleteTermination();
            done.Add("Maintainer deletes TERMINATED");
        }
        else if (koha.Termination is not null)
        {
            await WaiveAsync("ACCOUNT_RENEW", done);
            Assert.Null(await AnswerAsync(async () => (await staff.RenewAsync("PLAT")).Value!.StoppedAt));
            done.Add("Rejoin again");
        }

        await AssertNextAsync(next, done);
        Assert.Equal(new LedgerTotals(Held: 80m, PaidInCash: 230m), koha.Totals);
    }

    [Theory]
    [InlineData(InMemoryKoha.Terminated, Refused, Error, "Terminate again")]
    [InlineData(InMemoryKoha.Terminated, Lost, Error, "Finish")]
    [InlineData("DEPOSIT_OUT", Refused, "Deposit", "Finish")]
    [InlineData("DEPOSIT_OUT", Lost, "Deposit", "Finish")]
    [InlineData("FROM_DEPOSIT", Refused, "Deposit", "Finish")]
    [InlineData("FROM_DEPOSIT", Lost, "Deposit", "")]
    [InlineData("FROM_DEPOSIT", NotApplied, "Deposit", Maintainer)]
    public async Task Terminating_with_the_deposit_withdrawn(string write, WriteFault fault, string answer, string next)
    {
        await AssertTerminationAsync(
            (write, fault), owed: 12.50m, answer, next, new LedgerTotals(Held: 0m, HandedBack: 37.50m), "deposit_withdrawn");
    }

    [Theory]
    [InlineData(InMemoryKoha.Terminated, Refused, Error, "Terminate again")]
    [InlineData(InMemoryKoha.Terminated, Lost, Error, "Finish")]
    [InlineData("DONATION", Refused, "Deposit", "Finish")]
    [InlineData("DONATION", Lost, "Deposit", "Finish")]
    [InlineData("DEPOSIT_OUT", Refused, "Deposit", "Finish")]
    [InlineData("DEPOSIT_OUT", Lost, "Deposit", "Finish")]
    [InlineData("FROM_DEPOSIT", Refused, "Deposit", "Finish")]
    [InlineData("FROM_DEPOSIT", Lost, "Deposit", "")]
    [InlineData("FROM_DEPOSIT", NotApplied, "Deposit", Maintainer)]
    public async Task Terminating_with_a_donation(string write, WriteFault fault, string answer, string next)
    {
        await AssertTerminationAsync(
            (write, fault), owed: 12.50m, answer, next, new LedgerTotals(Held: 0m, HandedBack: 17.50m, Donated: 20m), "deposit_donated", donated: 20m);
    }

    [Theory]
    [InlineData(InMemoryKoha.Terminated, Refused, Error, "Terminate again")]
    [InlineData(InMemoryKoha.Terminated, Lost, Error, "Finish, Pay 12.50")]
    [InlineData("FROM_DEPOSIT", Refused, "Deposit", "Finish, Pay 12.50")]
    [InlineData("FROM_DEPOSIT", Lost, "Deposit", "Pay 12.50")]
    [InlineData("FROM_DEPOSIT", NotApplied, "Deposit", $"{Maintainer}, Pay 12.50")]
    [InlineData("PAYMENT", Refused, "Payment", "Pay 12.50")]
    [InlineData("PAYMENT", Lost, "Payment", "")]
    [InlineData("PAYMENT", NotApplied, "Payment", Maintainer)]
    public async Task Terminating_while_the_patron_owes_more_than_the_deposit_held(string write, WriteFault fault, string answer, string next)
    {
        await AssertTerminationAsync(
            (write, fault), owed: 62.50m, answer, next, new LedgerTotals(Held: 0m, PaidInCash: 12.50m), "deposit_withdrawn");
    }

    [Theory]
    [InlineData(InMemoryKoha.Terminated, Refused, Error, "Terminate again")]
    [InlineData(InMemoryKoha.Terminated, Lost, Error, "Finish")]
    [InlineData("DEPOSIT_KEPT", Refused, "Deposit", "Finish")]
    [InlineData("DEPOSIT_KEPT", Lost, "Deposit", "Finish")]
    [InlineData("FROM_DEPOSIT", Refused, "Deposit", "Finish")]
    [InlineData("FROM_DEPOSIT", Lost, "Deposit", "")]
    [InlineData("FROM_DEPOSIT", NotApplied, "Deposit", Maintainer)]
    public async Task Terminating_after_broken_rules_while_a_fine_is_owed_which_stays_owed(string write, WriteFault fault, string answer, string next)
    {
        await AssertTerminationAsync(
            (write, fault), owed: 12.50m, answer, next, new LedgerTotals(Held: 0m, Kept: 50m, Owed: 12.50m), "rules_broken", explanation: "Damaged a book");
        Assert.Equal("Damaged a book", koha.NoteOf("DEPOSIT_KEPT"));
    }

    /// <summary>The termination stopped after <c>TERMINATED</c>, and then Finish itself stops at each of its writes.</summary>
    [Theory]
    [InlineData("DONATION", Refused, "Finish fails, Finish")]
    [InlineData("DONATION", Lost, "Finish fails, Finish")]
    [InlineData("DEPOSIT_OUT", Refused, "Finish fails, Finish")]
    [InlineData("DEPOSIT_OUT", Lost, "Finish fails, Finish")]
    [InlineData("FROM_DEPOSIT", Refused, "Finish fails, Finish")]
    [InlineData("FROM_DEPOSIT", Lost, "Finish fails")]
    [InlineData("FROM_DEPOSIT", NotApplied, $"Finish fails, {Maintainer}")]
    public async Task Finishing_a_termination(string write, WriteFault fault, string next)
    {
        koha.HoldDeposit(50m);
        koha.Charge("OVERDUE", 12.50m);
        koha.Faults[InMemoryKoha.Terminated] = Lost;
        await Assert.ThrowsAsync<KohaFailedException>(() => staff.TerminateAsync("deposit_donated", donated: 20m));
        koha.Faults[write] = fault;

        await AssertNextAsync(next);

        Assert.Equal(new LedgerTotals(Held: 0m, HandedBack: 17.50m, Donated: 20m), koha.Totals);
        Assert.Empty(staff.Notices.Actions);
    }

    [Theory]
    [InlineData("FROM_DEPOSIT", Refused, "Finish fails, Finish")]
    [InlineData("FROM_DEPOSIT", Lost, "Finish fails")]
    [InlineData("FROM_DEPOSIT", NotApplied, $"Finish fails, {Maintainer}")]
    public async Task Finishing_a_hand_back(string write, WriteFault fault, string next)
    {
        koha.HoldDeposit(80m);
        koha.Faults["DEPOSIT_OUT"] = Lost;
        await Assert.ThrowsAsync<KohaFailedException>(() => staff.SettleAsync(-30m));
        koha.Faults[write] = fault;

        await AssertNextAsync(next);

        Assert.Equal(new LedgerTotals(Held: 50m, HandedBack: 30m), koha.Totals);
    }

    /// <summary>While a movement is unfinished, no other action that moves money can start.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Every_other_action_is_refused_until_the_movement_is_finished(bool terminated)
    {
        koha.HoldDeposit(80m);
        koha.Charge("OVERDUE", 5m);
        koha.Faults[terminated ? InMemoryKoha.Terminated : "FROM_DEPOSIT"] = terminated ? Lost : Refused;
        await Assert.ThrowsAsync<KohaFailedException>(
            () => terminated ? staff.TerminateAsync("deposit_withdrawn") : (Task)staff.SettleAsync(-30m));
        var writes = koha.Writes.Count;

        List<string> refusals =
        [
            (await staff.RenewAsync("GOLD")).Error!.Definition.Code,
            (await staff.TerminateAsync("deposit_withdrawn")).Error!.Definition.Code,
            (await staff.SettleAsync(-30m)).Error!.Definition.Code,
            (await staff.PayAsync(5m)).Error!.Definition.Code,
        ];

        Assert.All(refusals, code => Assert.Equal("deposits.unfinished", code));
        Assert.Equal(writes, koha.Writes.Count);
    }

    /// <summary>
    /// The backend stopped waiting for the hand-back of a termination, staff pressed Finish, and Koha then recorded the
    /// first hand-back too (part 5, "A late write"). Nothing more is written until staff correct one of the two (brief 061,
    /// part 5).
    /// </summary>
    [Fact]
    public async Task A_late_hand_back_after_the_finish_of_a_termination_is_refused_by_every_action()
    {
        koha.HoldDeposit(50m);
        koha.Faults["DEPOSIT_OUT"] = Refused;
        Assert.Equal("Deposit", await AnswerAsync(async () => (await staff.TerminateAsync("deposit_withdrawn")).Value!.StoppedAt));
        await AssertNextAsync("Finish");

        koha.Charge("DEPOSIT_OUT", 50m);

        Assert.Equal(new LedgerTotals(Held: 0m, HandedBack: 100m, Owed: 50m), koha.Totals);
        await AssertOnlyCorrectHelpsAsync("DEPOSIT_OUT");
    }

    /// <summary>
    /// The late hand-back arrives before staff press Finish, and the deposit held covers both hand-backs of 10, because a
    /// fine of 40 is owed. Finish settles the fine and one hand-back, and the other one then waits until staff correct it.
    /// </summary>
    [Fact]
    public async Task A_late_hand_back_that_the_deposit_held_covers_waits_after_the_finish_and_takes_no_money()
    {
        koha.HoldDeposit(50m);
        koha.Charge("OVERDUE", 40m);
        koha.Faults["DEPOSIT_OUT"] = Lost;
        Assert.Equal("Deposit", await AnswerAsync(async () => (await staff.TerminateAsync("deposit_withdrawn")).Value!.StoppedAt));
        koha.Charge("DEPOSIT_OUT", 10m);

        Assert.True((await staff.FinishAsync()).IsSuccess);

        Assert.Equal(new LedgerTotals(Held: 0m, HandedBack: 20m, Owed: 10m), koha.Totals);
        await AssertOnlyCorrectHelpsAsync("DEPOSIT_OUT");
    }

    /// <summary>
    /// The maintainer applied a stored credit of a termination after broken rules to the fine, so the kept deposit still
    /// waits although no deposit is held.
    /// </summary>
    [Fact]
    public async Task A_kept_deposit_whose_credit_went_to_a_fine_is_refused_by_every_action()
    {
        koha.HoldDeposit(50m);
        koha.Charge("OVERDUE", 50m);
        koha.Faults["FROM_DEPOSIT"] = NotApplied;
        Assert.Equal(
            "Deposit",
            await AnswerAsync(async () => (await staff.TerminateAsync("rules_broken", explanation: "Damaged a book")).Value!.StoppedAt));

        koha.ApplyCreditsToTheOldestCharges();

        Assert.Equal(new LedgerTotals(Held: 0m, Kept: 50m, Owed: 50m), koha.Totals);
        await AssertOnlyCorrectHelpsAsync("DEPOSIT_KEPT");
    }

    /// <summary>
    /// The second attempt handed back 30, and Koha then recorded the first attempt too. The deposit held covers it, so
    /// Finish gives it its credit, and Collect restores the deposit: the patron has received 30 in all.
    /// </summary>
    [Fact]
    public async Task A_late_hand_back_of_a_patron_who_is_not_terminated_is_put_right_with_finish_and_collect()
    {
        koha.HoldDeposit(80m);
        koha.Faults["DEPOSIT_OUT"] = Refused;
        await Assert.ThrowsAsync<KohaFailedException>(() => staff.SettleAsync(-30m));
        Assert.True((await staff.SettleAsync(-30m)).IsSuccess);

        koha.Charge("DEPOSIT_OUT", 30m);

        await AssertNextAsync("Finish, Collect 30.00");
        Assert.Equal(new LedgerTotals(Held: 50m, PaidInCash: 30m, HandedBack: 60m), koha.Totals);
    }

    /// <summary>One patron joins, upgrades, renews, terminates, and rejoins without a failure: the test of the whole ledger.</summary>
    [Fact]
    public async Task Without_a_failure_every_action_leaves_nothing_owed_and_the_deposit_of_the_type()
    {
        koha.Exists = false;

        await staff.AddPatronAsync("GOLD");
        Assert.Equal(new LedgerTotals(Held: 50m, PaidInCash: 150m), koha.Totals);

        await staff.UpgradeAsync("PLAT");
        Assert.Equal(80m, koha.Totals.Held);
        await staff.RenewAsync("SILVER");
        Assert.Equal(30m, koha.Totals.Held);
        koha.Charge("OVERDUE", 4m);
        await staff.TerminateAsync("deposit_donated", donated: 10m);
        Assert.Equal(new LedgerTotals(Held: 0m, PaidInCash: 280m, HandedBack: 66m, Donated: 10m), koha.Totals);

        // The renewal booked SILVER, so the patron rejoins with this type (brief 029, rule 8).
        await staff.RenewAsync("SILVER");
        Assert.Equal(new LedgerTotals(Held: 30m, PaidInCash: 360m, HandedBack: 66m, Donated: 10m), koha.Totals);
        Assert.Equal(
            [
                InMemoryKoha.Patron, "DEPOSIT 50.00", "PAYMENT 150.00",
                "UPGRADE 50.00", InMemoryKoha.Membership, "DEPOSIT 30.00", "PAYMENT 80.00",
                "ACCOUNT_RENEW 50.00", InMemoryKoha.NextType, InMemoryKoha.Membership, "PAYMENT 50.00", "DEPOSIT_OUT 50.00", "FROM_DEPOSIT 50.00",
                InMemoryKoha.Terminated, "DONATION 10.00", "DEPOSIT_OUT 16.00", "FROM_DEPOSIT 30.00",
                "ACCOUNT_RENEW 50.00", InMemoryKoha.Membership, InMemoryKoha.Rejoined, "DEPOSIT 30.00", "PAYMENT 80.00",
            ],
            koha.Writes);
    }

    private async Task AssertTerminationAsync(
        (string Write, WriteFault Fault) failure,
        decimal owed,
        string answer,
        string next,
        LedgerTotals end,
        string reason,
        decimal? donated = null,
        string? explanation = null)
    {
        koha.HoldDeposit(50m);
        koha.Charge("OVERDUE", owed);
        koha.Faults[failure.Write] = failure.Fault;

        Assert.Equal(answer, await AnswerAsync(async () => (await staff.TerminateAsync(reason, donated, explanation)).Value!.StoppedAt));
        Assert.Empty(staff.Notices.Actions);

        List<string> done = [];
        if (koha.Termination is null)
        {
            Assert.Null(await AnswerAsync(async () => (await staff.TerminateAsync(reason, donated, explanation)).Value!.StoppedAt));
            done.Add("Terminate again");
        }

        // After broken rules, the fines stay owed, so staff do not press Pay.
        await AssertNextAsync(next, done, pay: reason != "rules_broken");
        Assert.Equal(end, koha.Totals);
    }

    /// <summary>The step at which the action stopped, <see cref="Error"/> when it answered with the failure of Koha, or <c>null</c>.</summary>
    private static async Task<string?> AnswerAsync<TStep>(Func<Task<TStep?>> action)
        where TStep : struct, Enum
    {
        try
        {
            return (await action())?.ToString();
        }
        catch (KohaFailedException)
        {
            return Error;
        }
    }

    private async Task AssertNextAsync(string expected, List<string>? done = null, bool pay = true)
    {
        var pressed = await staff.FollowTheFinesTabAsync(pay);
        Assert.Equal(expected, string.Join(", ", [.. done ?? [], .. pressed.Length == 0 ? (string[])[] : [pressed]]));
        Assert.Empty(koha.Faults);
    }

    /// <summary>Every action is refused without a write except "Correct" on the waiting charge, after which nothing is unfinished or owed.</summary>
    private async Task AssertOnlyCorrectHelpsAsync(string waiting)
    {
        var writes = koha.Writes.Count;

        List<string?> refusals =
        [
            (await staff.FinishAsync()).Error?.Definition.Code,
            (await staff.SettleAsync(50m)).Error?.Definition.Code,
            (await staff.PayAsync(50m)).Error?.Definition.Code,
            (await staff.WaiveAsync(waiting)).Error?.Definition.Code,
            (await staff.UpgradeAsync("PLAT")).Error?.Definition.Code,
            (await staff.RenewAsync("GOLD")).Error?.Definition.Code,
            (await staff.TerminateAsync("deposit_withdrawn")).Error?.Definition.Code,
        ];

        Assert.Equal(["deposits.cannot_finish", .. Enumerable.Repeat("deposits.unfinished", 6)], refusals);
        Assert.Equal(writes, koha.Writes.Count);

        Assert.Null(await staff.CorrectChargeAsync(koha.Newest(waiting)));
        await AssertNextAsync("");
        Assert.Equal((0m, 0m), (koha.Totals.Owed, koha.Totals.Unapplied));
    }

    /// <summary>Waives the fee when Koha recorded it, as brief 029, part 5, tells staff.</summary>
    private async Task WaiveAsync(string debitType, List<string> done)
    {
        if (koha.Totals.Owed > 0m)
        {
            Assert.True((await staff.WaiveAsync(debitType)).IsSuccess);
            done.Add("Waive");
        }
    }
}
