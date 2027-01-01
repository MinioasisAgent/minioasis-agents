using Minioasis.Application.Deposits.Requests;
using Minioasis.Application.Deposits.UseCases;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Money.Abstractions;
using Minioasis.Application.Money.Models;
using Minioasis.Application.Money.Requests;
using Minioasis.Application.Money.Responses;
using Minioasis.Application.Money.UseCases;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.UseCases;
using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The checks of brief 061 against the test Koha (TS-013): every form of a correction, what "Finish" does after a
/// correction that stopped or was recorded twice, and the log as the page "Money" reads it. They run the use cases of
/// Application with the Koha integration, as Api does, and skip themselves when the five MINIOASIS_TEST_KOHA_* variables
/// are absent.
/// </summary>
/// <remarks>
/// They need the types of <see cref="DepositLedgerTestKohaChecks"/>, the debit types <c>PAYMENT_REVERSED</c> and
/// <c>WAIVER_REVERSED</c>, the credit types <c>OUT_REVERSED</c>, <c>DONATION_REVERSED</c>, and <c>KEPT_REVERSED</c>, and
/// Koha's setting <c>FinesLog</c>. They compare the totals of a whole day before and after each step, so they run alone.
/// Their patrons have a surname that starts with CHECK061; the clean-up hands back the deposit and deletes them.
/// </remarks>
[Trait("Category", "TestKoha")]
[Collection(WholeListCollection.Name)]
public sealed class MoneyTestKohaChecks
{
    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private static readonly MoneyTotalsResponse None = new(0m, 0m, 0m, 0m, 0m, 0m, 0m);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    /// <summary>
    /// Rules 1 to 3 and step 7: a payment in parts until nothing is left, a waiver, an unpaid deposit, and each charge that
    /// waits for its credit. After each step, the deposit held, the balance, and the totals of the day are confirmed.
    /// </summary>
    [Fact]
    public async Task Each_correction_with_one_write_changes_the_balance_and_the_totals_and_never_the_deposit_held()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        await using var desk = await Desk.OpenAsync(settings!);
        var payment = await desk.NewestAsync("payment");

        await desk.StepAsync(() => desk.CorrectCreditAsync(payment, 20m), balance: 20m, totals: None with
        {
            Received = -20m,
            Cash = -20m
        });
        Assert.Equal(30m, await desk.CorrectableAsync(payment));
        await desk.StepAsync(() => desk.CorrectCreditAsync(payment, 10.55m), balance: 10.55m, totals: None with
        {
            Received = -10.55m,
            Cash = -10.55m
        });
        await desk.StepAsync(() => desk.CorrectCreditAsync(payment, 19.45m), balance: 19.45m, totals: None with
        {
            Received = -19.45m,
            Cash = -19.45m
        });
        Assert.Equal(0m, await desk.CorrectableAsync(payment));
        await desk.StepAsync(() => desk.CorrectCreditAsync(payment, 0.01m, shown: 0.01m), refusal: "fines.correction_changed");

        // Step 9: staff waive the newest "Payment reversed". Step 10: they take payment for the others.
        var reversed = await desk.NewestAsync("payment_reversed");
        await desk.StepAsync(() => desk.WaiveAsync(reversed), balance: -19.45m, totals: None with
        {
            Waived = 19.45m
        });
        await desk.StepAsync(() => desk.PayAsync(30.55m), balance: -30.55m, totals: None with
        {
            Received = 30.55m,
            Cash = 30.55m
        });

        var waiver = await desk.NewestAsync("waiver");
        await desk.StepAsync(() => desk.CorrectCreditAsync(waiver, 19.45m), balance: 19.45m, totals: None with
        {
            Waived = -19.45m
        });
        await desk.StepAsync(() => desk.CorrectCreditAsync(waiver, 19.45m, shown: 19.45m), refusal: "fines.correction_changed");
        var waiverReversed = await desk.NewestAsync("waiver_reversed");
        await desk.StepAsync(() => desk.WaiveAsync(waiverReversed), balance: -19.45m, totals: None with
        {
            Waived = 19.45m
        });

        var unpaid = 0;
        await desk.StepAsync(async () => unpaid = await desk.AddChargeAsync("DEPOSIT", 30m), balance: 30m, totals: None with
        {
            DepositsHeld = 30m
        });
        await desk.StepAsync(() => desk.CorrectChargeAsync(unpaid), balance: -30m, totals: None with
        {
            DepositsHeld = -30m
        });
        await desk.StepAsync(() => desk.CorrectChargeAsync(unpaid), refusal: "fines.not_correctable");

        foreach (var (type, amount) in new[] { ("DEPOSIT_OUT", 20m), ("DONATION", 10m), ("DEPOSIT_KEPT", 5.25m) })
        {
            var waiting = 0;
            await desk.StepAsync(async () => waiting = await desk.AddChargeAsync(type, amount), balance: amount, totals: Of(type, amount));
            await desk.StepAsync(() => desk.CorrectChargeAsync(waiting), balance: -amount, totals: Of(type, -amount));
            await desk.StepAsync(() => desk.CorrectChargeAsync(waiting), refusal: "fines.not_correctable");
        }

        await desk.AssertTheLogAndTheAccountAgreeAsync(held: 50m);
    }

    /// <summary>Rules 4 and 5 for each type: the two writes, the stop after the first one, and the first one recorded twice.</summary>
    [Theory]
    [InlineData("DEPOSIT_OUT", "hand_back_reversed")]
    [InlineData("DONATION", "donation_reversed")]
    [InlineData("DEPOSIT_KEPT", "deposit_kept_reversed")]
    public async Task The_correction_of_a_settled_entry_raises_the_deposit_held_once_also_when_finish_completes_it(string type, string reversalKind)
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        await using var desk = await Desk.OpenAsync(settings!);

        // A fine stays owed throughout, so a credit that settled a wrong charge would show.
        await desk.AddChargeAsync("MANUAL", 3m);

        // The two writes of rule 4.
        var first = await desk.TakeOutAsync(type, 20m);
        await desk.StepAsync(() => desk.CorrectChargeAsync(first), held: 20m, totals: Of(type, -20m) with
        {
            DepositsHeld = 20m
        });
        await desk.StepAsync(() => desk.CorrectChargeAsync(first), refusal: "fines.not_correctable");

        // The correction stops after its first write, and "Finish" adds the credit with the same note.
        var second = await desk.TakeOutAsync(type, 20m);
        var note = Note(second);
        await desk.AddChargeAsync("DEPOSIT", 20m, note);
        Assert.Equal(new PatronDepositResponse(30m, 50m, 0m, Unfinished: true), (await desk.FinesAsync()).Deposit);
        await desk.StepAsync(() => desk.PayAsync(3m), refusal: "deposits.unfinished");
        await desk.StepAsync(() => desk.CorrectChargeAsync(second), refusal: "deposits.unfinished");
        await desk.StepAsync(desk.FinishAsync, held: 20m, balance: -20m, totals: Of(type, -20m));
        Assert.Equal((reversalKind, note), ((await desk.CreditsAsync())[0].Kind, (await desk.CreditsAsync())[0].Reason));

        // Koha records the same first write once more after the correction is complete.
        await desk.AddChargeAsync("DEPOSIT", 20m, note);
        await desk.StepAsync(desk.FinishAsync, balance: -20m, totals: None with
        {
            DepositsHeld = -20m
        });
        Assert.Equal(("from_deposit", note), ((await desk.CreditsAsync())[0].Kind, (await desk.CreditsAsync())[0].Reason));

        // Koha records it twice before "Finish", and a hand-back waits too.
        var third = await desk.TakeOutAsync(type, 20m);
        await desk.AddChargeAsync("DEPOSIT", 20m, Note(third));
        await desk.AddChargeAsync("DEPOSIT", 20m, Note(third));
        await desk.AddChargeAsync("DEPOSIT_OUT", 10m);
        await desk.StepAsync(desk.FinishAsync, held: 10m, balance: -50m, totals: Of(type, -20m) with
        {
            DepositsHeld = -30m
        });
        await desk.StepAsync(desk.FinishAsync, refusal: "deposits.nothing_to_finish");

        var fines = await desk.FinesAsync();
        Assert.Equal((3m, 0m, new PatronDepositResponse(40m, 50m, 0m, Unfinished: false)), (fines.Owed, fines.UnappliedCredit, fines.Deposit));
        await desk.AssertTheLogAndTheAccountAgreeAsync(held: 40m);
    }

    /// <summary>
    /// A termination whose hand-back Koha recorded twice (part 5), and one that lacks a part of its hand-back while a fine
    /// is owed.
    /// </summary>
    [Fact]
    public async Task A_second_hand_back_of_a_terminated_patron_is_corrected_and_a_smaller_one_gets_the_difference()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        await using var desk = await Desk.OpenAsync(settings!);
        await desk.TerminateAsync();
        await desk.AddChargeAsync("DEPOSIT_OUT", 20m);
        await desk.AddChargeAsync("MANUAL", 5m);

        await desk.StepAsync(desk.FinishAsync, held: -50m, balance: -25m, totals: None with
        {
            HandedBack = 25m,
            Cash = -25m,
            DepositsHeld = -50m
        });

        var late = await desk.AddChargeAsync("DEPOSIT_OUT", 45m);
        await desk.StepAsync(desk.FinishAsync, refusal: "deposits.cannot_finish");
        await desk.StepAsync(() => desk.CorrectChargeAsync(late), balance: -45m, totals: None with
        {
            HandedBack = -45m,
            Cash = 45m
        });
        await desk.StepAsync(desk.FinishAsync, refusal: "deposits.nothing_to_finish");
        await desk.AssertTheLogAndTheAccountAgreeAsync(held: 0m);
    }

    /// <summary>
    /// A payment that Koha recorded twice when nothing was owed stays as unapplied credit, and its correction makes the
    /// balance and the cash right (part 5).
    /// </summary>
    [Fact]
    public async Task A_payment_recorded_twice_is_corrected_while_koha_keeps_its_unapplied_credit()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        await using var desk = await Desk.OpenAsync(settings!);
        await desk.PostCreditAsync("PAYMENT", 50m);
        var second = await desk.NewestAsync("payment");

        await desk.StepAsync(() => desk.CorrectCreditAsync(second, 50m), balance: 50m, totals: None with
        {
            Received = -50m,
            Cash = -50m
        });

        var fines = await desk.FinesAsync();
        Assert.Equal((50m, 50m), (fines.Owed, fines.UnappliedCredit));
        Assert.Equal(0m, await desk.BalanceAsync());
    }

    /// <summary>
    /// Rule 7: reasons with Chinese characters, both kinds of quotation mark, a backslash, <c>$</c>, and <c>@</c>, and
    /// reasons that imitate the log. Koha keeps each one, and the page "Money" reads the type and the amount of its row.
    /// </summary>
    [Fact]
    public async Task Every_reason_is_kept_and_the_log_row_is_read_whatever_the_reason_holds()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        string[] reasons =
        [
            """It's a "test" \ of $5 and a@b, ends with \""",
            """没有还 'it' "还" \ $5 @x \x{6ca1} \""",
            "Line one\nline two 'amount' => 999,\n'debit_type_code' => 'DEPOSIT'",
            "é \"amount\" => 999, \"credit_type_code\" => \"PAYMENT\" }; $VAR1 = {",
            "😀 100% #{x} PAYMENT DEPOSIT FROM_DEPOSIT",
        ];
        await using var desk = await Desk.OpenAsync(settings!);
        var payment = await desk.NewestAsync("payment");

        for (var index = 0; index < reasons.Length; index++)
        {
            var reason = reasons[index];
            var amount = 1.25m + index;
            await desk.StepAsync(() => desk.CorrectCreditAsync(payment, amount, reason: reason), balance: amount, totals: None with
            {
                Received = -amount,
                Cash = -amount
            });
            Assert.Equal(Note(payment, reason), (await desk.ChargesAsync()).Single(charge => charge.Id == Text(desk.NewestChargeId)).Note);
        }

        var entries = await desk.MoneyEntriesAsync();
        Assert.Equal(
            [("payment_reversed", 5.25m), ("payment_reversed", 4.25m), ("payment_reversed", 3.25m), ("payment_reversed", 2.25m), ("payment_reversed", 1.25m), ("payment", 50m), ("deposit_collected", 50m)],
            entries.Select(entry => (entry.Kind, entry.Amount)));
        await desk.AssertTheLogAndTheAccountAgreeAsync(held: 50m);
    }

    /// <summary>
    /// The list of the deposits and the entries name the patron, and after Koha deleted the patron only the number is left.
    /// The period is compared as a moment, whatever its offset from UTC is (rule 8).
    /// </summary>
    [Fact]
    public async Task A_deleted_patron_keeps_the_entries_under_the_number_and_a_moment_counts_at_any_offset()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        await using var desk = await Desk.OpenAsync(settings!);
        await desk.AddChargeAsync("MANUAL", 3m);

        var entry = (await desk.MoneyEntriesAsync())[0];
        Assert.Equal((Text(desk.Patron), $"Money {desk.Surname}"), (entry.Patron.Id, entry.Patron.Name));
        Assert.Equal(3m, (await desk.DepositAsync())!.Owes);

        var gateway = desk.Host.Resolve<IMoneyGateway>();
        var at = entry.At.ToOffset(TimeSpan.FromHours(-5));
        Assert.Contains(await gateway.ReadEntriesAsync(at, at.AddSeconds(1), Cancellation), logged => IsPayment(logged, entry.At));
        Assert.DoesNotContain(await gateway.ReadEntriesAsync(at.AddSeconds(1), null, Cancellation), logged => IsPayment(logged, entry.At));
        Assert.DoesNotContain(await gateway.ReadEntriesAsync(null, at, Cancellation), logged => IsPayment(logged, entry.At));

        await desk.DeletePatronAsync();

        Assert.Equal(new MoneyPatronResponse(Text(desk.Patron), null, null), (await desk.MoneyEntriesAsync())[0].Patron);
        Assert.Null(await desk.DepositAsync());

        bool IsPayment(LoggedMoneyEntry logged, DateTimeOffset moment) =>
            logged.Type == "PAYMENT" && logged.PatronNumber == desk.Patron && logged.At == moment;
    }

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Note(int id, string reason = "Wrong") => $"Corrects entry {id}: {reason}";

    /// <summary>What an entry of the type changes in the totals, without its effect on the deposit held.</summary>
    private static MoneyTotalsResponse Of(string type, decimal amount) => type switch
    {
        "DEPOSIT_OUT" => None with { HandedBack = amount, Cash = -amount },
        "DONATION" => None with { Donated = amount },
        _ => None with { Kept = amount },
    };

    /// <summary>
    /// One new patron of the type <c>DEPCHECK</c>, whose deposit of 50 is paid, and the buttons of the patron's Fines tab.
    /// </summary>
    private sealed class Desk : IAsyncDisposable
    {
        private readonly HttpClient client;
        private readonly TestKohaPatrons patrons;
        private string? refused;

        private Desk(TestKohaSettings settings)
        {
            Host = new TestKohaHost(settings);
            client = Host.CreateApiClient();
            patrons = new TestKohaPatrons(client);
        }

        public TestKohaHost Host
        {
            get;
        }

        public int Patron
        {
            get; private set;
        }

        public string Surname { get; } = $"CHECK061{TestKohaPatrons.Unique()}";

        /// <summary>The number of the charge that the last correction of a credit recorded.</summary>
        public int NewestChargeId
        {
            get; private set;
        }

        private static string Today => TestKohaHost.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        public static async Task<Desk> OpenAsync(TestKohaSettings settings)
        {
            var desk = new Desk(settings);
            try
            {
                await TestKohaDepositType.EnsureAsync(desk.Host, desk.client);
                var added = await desk.Host.Resolve<AddPatronUseCase>()
                    .ExecuteAsync(
                        new AddPatronRequest
                        {
                            FirstName = "Money",
                            LastName = desk.Surname,
                            PatronTypeId = TestKohaDepositType.Code,
                            Gender = "female",
                            IdNumber = desk.Surname,
                            Mobile = "012-345 6789",
                        },
                        Cancellation)
                    .WaitAsync(CheckLimit, Cancellation);
                Assert.True(added.IsSuccess, added.Error?.Definition.Code);
                Assert.Null(added.Value.StoppedAt);
                desk.Patron = int.Parse(added.Value.Id, CultureInfo.InvariantCulture);
                return desk;
            }
            catch
            {
                await desk.DisposeAsync();
                throw;
            }
        }

        /// <summary>
        /// Runs one step and confirms how much it changed the deposit held, the balance, and the totals of today, or that
        /// it was refused with <paramref name="refusal"/> and changed nothing.
        /// </summary>
        public async Task StepAsync(
            Func<Task> step,
            decimal held = 0m,
            decimal balance = 0m,
            MoneyTotalsResponse? totals = null,
            string? refusal = null)
        {
            var before = (Held: (await FinesAsync()).Deposit.Held, Balance: await BalanceAsync(), Totals: await TotalsAsync());

            refused = null;
            await step();
            Assert.Equal(refusal, refused);

            Assert.Equal((before.Held + held, before.Balance + balance), ((await FinesAsync()).Deposit.Held, await BalanceAsync()));
            var change = totals ?? None;
            var now = await TotalsAsync();
            Assert.Equal(
                change,
                new MoneyTotalsResponse(
                    now.Received - before.Totals.Received,
                    now.HandedBack - before.Totals.HandedBack,
                    now.Cash - before.Totals.Cash,
                    now.Donated - before.Totals.Donated,
                    now.Kept - before.Totals.Kept,
                    now.Waived - before.Totals.Waived,
                    now.DepositsHeld - before.Totals.DepositsHeld));
        }

        public async Task CorrectChargeAsync(int charge) =>
            refused = (await Host.Resolve<CorrectChargeUseCase>()
                .ExecuteAsync(new CorrectChargeRequest(Text(Patron), Text(charge), "Wrong"), Cancellation)
                .WaitAsync(CheckLimit, Cancellation)).Error?.Definition.Code;

        public async Task CorrectCreditAsync(int credit, decimal amount, decimal? shown = null, string reason = "Wrong")
        {
            refused = (await Host.Resolve<CorrectCreditUseCase>()
                .ExecuteAsync(new CorrectCreditRequest(Text(Patron), Text(credit), reason, amount, shown ?? await CorrectableAsync(credit)), Cancellation)
                .WaitAsync(CheckLimit, Cancellation)).Error?.Definition.Code;
            NewestChargeId = (await ChargesAsync()).Max(charge => int.Parse(charge.Id, CultureInfo.InvariantCulture));
        }

        public async Task FinishAsync() =>
            refused = (await Host.Resolve<FinishDepositUseCase>()
                .ExecuteAsync(new FinishDepositRequest(Text(Patron)), Cancellation)
                .WaitAsync(CheckLimit, Cancellation)).Error?.Definition.Code;

        public async Task PayAsync(decimal amount) =>
            refused = (await Host.Resolve<PayFinesUseCase>()
                .ExecuteAsync(new PayFinesRequest(Text(Patron), amount), Cancellation)
                .WaitAsync(CheckLimit, Cancellation)).Error?.Definition.Code;

        public async Task WaiveAsync(int charge) =>
            refused = (await Host.Resolve<WaiveChargeUseCase>()
                .ExecuteAsync(new WaiveChargeRequest(Text(Patron), Text(charge), "Given back in cash"), Cancellation)
                .WaitAsync(CheckLimit, Cancellation)).Error?.Definition.Code;

        /// <summary>Records only the termination, as one that stopped after its first write leaves it (brief 060, part 5).</summary>
        public Task TerminateAsync() =>
            Host.Resolve<IPatronMarkGateway>()
                .AddTerminationAsync(Id, TestKohaHost.Today, TerminationReason.DepositWithdrawn, null, null, Cancellation)
                .WaitAsync(CheckLimit, Cancellation);

        /// <summary>Records one charge with the gateway and nothing more, as a write that stopped or came late does.</summary>
        public Task<int> AddChargeAsync(string type, decimal amount, string? note = null) =>
            Host.Resolve<IPatronAccountGateway>().AddChargeAsync(Id, type, amount, note, Cancellation).WaitAsync(CheckLimit, Cancellation);

        /// <summary>Records a charge that takes the amount out of the deposit, with its credit, and returns its number.</summary>
        public async Task<int> TakeOutAsync(string type, decimal amount)
        {
            var charge = await AddChargeAsync(type, amount);
            await FinishAsync();
            Assert.Null(refused);
            return charge;
        }

        /// <summary>Records a credit that names no charge.</summary>
        public async Task PostCreditAsync(string type, decimal amount)
        {
            using var response = await client.PostAsJsonAsync(
                $"patrons/{Patron}/account/credits",
                new
                {
                    credit_type = type,
                    amount,
                    library_id = TestKohaHost.LibraryId
                },
                Cancellation);
            Assert.True(response.IsSuccessStatusCode, $"Koha answered {(int)response.StatusCode} to the credit.");
        }

        public async Task<PatronFinesResponse> FinesAsync() =>
            (await Host.Resolve<GetPatronFinesUseCase>()
                .ExecuteAsync(new GetPatronFinesRequest(Text(Patron)), Cancellation)
                .WaitAsync(CheckLimit, Cancellation)).Value!;

        public Task<decimal> BalanceAsync() => patrons.BalanceAsync(Patron);

        public async Task<IReadOnlyList<ChargeResponse>> ChargesAsync() =>
            (await Host.Resolve<ListPatronChargesUseCase>()
                .ExecuteAsync(new ListPatronChargesRequest(Text(Patron), "1", "100"), Cancellation)
                .WaitAsync(CheckLimit, Cancellation)).Value!.Charges;

        public async Task<IReadOnlyList<CreditResponse>> CreditsAsync() =>
            (await Host.Resolve<ListPatronCreditsUseCase>()
                .ExecuteAsync(new ListPatronCreditsRequest(Text(Patron), "1", "100"), Cancellation)
                .WaitAsync(CheckLimit, Cancellation)).Value!.Credits;

        /// <summary>The number of the newest entry of the kind.</summary>
        public async Task<int> NewestAsync(string kind) =>
            (await ChargesAsync()).Select(charge => (charge.Id, charge.Kind))
                .Concat((await CreditsAsync()).Select(credit => (credit.Id, credit.Kind)))
                .Where(entry => entry.Kind == kind)
                .Max(entry => int.Parse(entry.Id, CultureInfo.InvariantCulture));

        public async Task<decimal> CorrectableAsync(int credit) => (await CreditsAsync()).Single(line => line.Id == Text(credit)).Correctable;

        /// <summary>The entries of the patron on the page "Money" of today, newest first.</summary>
        public async Task<IReadOnlyList<MoneyEntryResponse>> MoneyEntriesAsync()
        {
            List<MoneyEntryResponse> entries = [];
            for (var page = 1; ; page++)
            {
                var answer = await SearchAsync(page);
                entries.AddRange(answer.Entries.Where(entry => entry.Patron.Id == Text(Patron)));
                if (page * 100 >= answer.Total)
                {
                    return entries;
                }
            }
        }

        /// <summary>The patron's line in the list "Deposits held" of today, or <c>null</c>.</summary>
        public async Task<DepositHeldResponse?> DepositAsync()
        {
            for (var page = 1; ; page++)
            {
                var answer = (await Host.Resolve<SearchDepositsHeldUseCase>()
                    .ExecuteAsync(new SearchDepositsHeldRequest(Today, page, 100), Cancellation)
                    .WaitAsync(CheckLimit, Cancellation)).Value!;
                if (answer.Deposits.SingleOrDefault(deposit => deposit.Patron.Id == Text(Patron)) is { } found)
                {
                    return found;
                }

                if (page * 100 >= answer.Total)
                {
                    return null;
                }
            }
        }

        /// <summary>
        /// The log and the account give the same deposit held, and the log holds each entry of the account of the types that
        /// it reads, no more and no fewer.
        /// </summary>
        public async Task AssertTheLogAndTheAccountAgreeAsync(decimal held)
        {
            Assert.Equal((held, held), ((await FinesAsync()).Deposit.Held, (await DepositAsync())?.Held ?? 0m));
            var account = (await ChargesAsync()).Where(charge => charge.Kind != "other").Select(charge => (charge.Kind, charge.Amount))
                .Concat((await CreditsAsync()).Select(credit => (credit.Kind, credit.Amount)));
            Assert.Equal(account.Order(), (await MoneyEntriesAsync()).Select(entry => (entry.Kind, entry.Amount)).Order());
        }

        /// <summary>Removes the patron now, as the clean-up does.</summary>
        public ValueTask DeletePatronAsync()
        {
            patrons.Created(Patron);
            return patrons.DisposeAsync();
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                foreach (var found in await patrons.FindBySurnameAsync(Surname))
                {
                    patrons.Created(found);
                }

                await patrons.DisposeAsync();
            }
            finally
            {
                client.Dispose();
                Host.Dispose();
            }
        }

        private PatronId Id => PatronId.TryCreate(Patron, out var id) ? id : throw new InvalidOperationException();

        private async Task<MoneyTotalsResponse> TotalsAsync() => (await SearchAsync(1)).Totals;

        private async Task<MoneyPageResponse> SearchAsync(int page) =>
            (await Host.Resolve<SearchMoneyUseCase>()
                .ExecuteAsync(new SearchMoneyRequest(Today, Today, page, 100), Cancellation)
                .WaitAsync(CheckLimit, Cancellation)).Value!;
    }
}
