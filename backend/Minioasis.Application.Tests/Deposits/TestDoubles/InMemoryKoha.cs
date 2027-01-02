using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Memberships.Abstractions;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Money.Abstractions;
using Minioasis.Application.Money.Models;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Minioasis.Application.Tests.Shared.TestDoubles;
using System.Globalization;

namespace Minioasis.Application.Tests.Deposits.TestDoubles;

/// <summary>
/// One patron and the patron's account, kept in memory as Koha keeps them, so that a test can stop an action at any
/// write and then run the next action on what Koha really holds (brief 060, part 5; brief 061, part 5). A credit settles
/// the charges that it names, the oldest first whatever their order in the request (test Koha, 26.11, 2027-01-01), and
/// what is left of it settles the other owed charges (test Koha, 26.11, 2026-12-31). A new charge does not use an older
/// unapplied credit. The log holds every entry, also one that a failed write left behind.
/// </summary>
internal sealed class InMemoryKoha :
    IPatronAccountGateway, IMembershipGateway, IGetPatronGateway, IPatronMarkGateway, IAddPatronGateway, IMoneyGateway
{
    /// <summary>The names of the writes that are not entries of the account; an entry has the name of its Koha type.</summary>
    public const string Patron = "patron", Membership = "membership", NextType = "NEXT_TYPE", Terminated = "TERMINATED", Rejoined = "delete TERMINATED";

    private const int TerminationId = 77;

    private static readonly DateTimeOffset RecordedAt = new(2026, 12, 12, 10, 0, 0, TimeSpan.FromHours(8));

    private readonly List<Debit> debits = [];
    private readonly List<Credit> credits = [];
    private readonly List<string> writes = [];
    private int lastId = 100;
    private StoredBooking? booking;
    private StoredPaidFee? paidFee;

    /// <summary>The next write of each name given fails once, as the value says. A failed read has the name "read owed".</summary>
    public Dictionary<string, WriteFault> Faults { get; } = [];

    /// <summary>Whether Koha holds the patron; false only until <c>addPatron</c> has created it.</summary>
    public bool Exists { get; set; } = true;

    public string PatronTypeId { get; set; } = "GOLD";

    public DateOnly ExpiryDate { get; set; } = new(2027, 6, 29);

    public PatronTermination? Termination
    {
        get; set;
    }

    /// <summary>Each write that reached Koha, by its name and, for an entry, its amount, such as <c>DEPOSIT 50.00</c>.</summary>
    public IReadOnlyList<string> Writes => writes;

    /// <summary>What the entries of the account add up to.</summary>
    public LedgerTotals Totals => new(
        Held: debits.Where(debit => debit.Type == "DEPOSIT").Sum(debit => debit.Amount - debit.Owed) - Taken,
        PaidInCash: credits.Where(credit => credit.Type == "PAYMENT").Sum(credit => credit.Amount),
        HandedBack: Charged("DEPOSIT_OUT"),
        Donated: Charged("DONATION"),
        Kept: Charged("DEPOSIT_KEPT"),
        Owed: debits.Sum(debit => debit.Owed),
        Unapplied: credits.Sum(credit => credit.Unapplied));

    private decimal Taken => credits.Where(credit => credit.Type == "FROM_DEPOSIT").Sum(credit => credit.Amount);

    /// <summary>
    /// Records a charge without counting it in <see cref="Writes"/>: a fine of Koha's own jobs, or an entry that Koha
    /// records after the backend stopped waiting for it (brief 060, part 5).
    /// </summary>
    public int Charge(string type, decimal amount, string? note = null)
    {
        debits.Add(new Debit(++lastId, type, amount, note) { Owed = amount });
        return lastId;
    }

    /// <summary>As <see cref="Charge"/>, for a credit, which settles the charges that it names and then the others.</summary>
    public int RecordCredit(string type, decimal amount, IReadOnlyList<int> chargeIds, string? note = null)
    {
        var credit = new Credit(++lastId, type, amount, chargeIds, note) { Unapplied = amount };
        credits.Add(credit);
        Apply(credit);
        return lastId;
    }

    /// <summary>Gives the patron a deposit held of <paramref name="amount"/> that was collected before the test.</summary>
    public int HoldDeposit(decimal amount)
    {
        debits.Add(new Debit(++lastId, "DEPOSIT", amount, Note: null) { Owed = 0m });
        return lastId;
    }

    /// <summary>
    /// Every entry of the account in Koha's order, such as <c>DEPOSIT 30.00 [Corrects entry 15: Wrong]</c>.
    /// </summary>
    public IReadOnlyList<string> Entries =>
    [
        .. debits.Select(debit => (debit.Id, debit.Type, debit.Amount, debit.Note))
            .Concat(credits.Select(credit => (credit.Id, credit.Type, credit.Amount, credit.Note)))
            .OrderBy(entry => entry.Id)
            .Select(entry => FormattableString.Invariant($"{entry.Type} {entry.Amount:0.00}{(entry.Note is null ? "" : $" [{entry.Note}]")}")),
    ];

    /// <summary>The number of the newest entry of the type.</summary>
    public int Newest(string type) =>
        debits.Where(debit => debit.Type == type).Select(debit => debit.Id)
            .Concat(credits.Where(credit => credit.Type == type).Select(credit => credit.Id))
            .Max();

    /// <summary>What the maintainer does in Koha when a credit was stored but not applied: it settles the charges that it named.</summary>
    public void ApplyCredits() => credits.ForEach(Apply);

    /// <summary>
    /// What the maintainer may do in Koha instead: it settles the oldest charges, whatever charges the credit named.
    /// </summary>
    public void ApplyCreditsToTheOldestCharges() => credits.ForEach(credit => Apply(credit, debits));

    /// <summary>What the maintainer does in Koha when the deletion of <c>TERMINATED</c> failed (brief 030, part 5).</summary>
    public void DeleteTermination() => Termination = null;

    public Task<PatronAccount> ReadAccountAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Task.FromResult(new PatronAccount(
            Totals.Owed,
            Totals.Unapplied,
            Totals.Owed - Totals.Unapplied,
            [.. debits.Where(debit => debit.Owed > 0m).Select(debit => new OwedCharge(debit.Id, debit.Type, debit.Owed, null, null))]));

    public Task<IReadOnlyList<AccountCharge>> ListOwedChargesAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Faults.Remove("read owed")
            ? Task.FromException<IReadOnlyList<AccountCharge>>(KohaFailure.Unavailable())
            : Charges(debit => debit.Owed > 0m);

    public Task<IReadOnlyList<AccountCharge>> ListLedgerChargesAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Charges(debit => debit.Type is "DEPOSIT" or "DEPOSIT_OUT" or "DONATION" or "DEPOSIT_KEPT" or "PAYMENT_REVERSED" or "WAIVER_REVERSED");

    public Task<IReadOnlyList<AccountCredit>> ListLedgerCreditsAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<AccountCredit>>(
        [
            .. credits.Where(credit => credit.Type is "FROM_DEPOSIT" or "OUT_REVERSED" or "DONATION_REVERSED" or "KEPT_REVERSED").Select(ToAccountCredit),
        ]);

    public Task<AccountCredit?> ReadCreditAsync(PatronId patronId, ChargeId creditId, CancellationToken cancellationToken) =>
        Task.FromResult(credits.Where(credit => credit.Id == creditId.Value).Select(ToAccountCredit).SingleOrDefault());

    public async Task<AccountCharge?> ReadChargeAsync(PatronId patronId, ChargeId chargeId, CancellationToken cancellationToken) =>
        (await Charges(debit => debit.Id == chargeId.Value)).SingleOrDefault();

    public Task<int> AddChargeAsync(PatronId patronId, string debitType, decimal amount, string? note, CancellationToken cancellationToken)
    {
        Write(debitType, amount, () => debits.Add(new Debit(++lastId, debitType, amount, note) { Owed = amount }));
        return Task.FromResult(lastId);
    }

    public Task TakeFromDepositAsync(PatronId patronId, decimal amount, IReadOnlyList<int> chargeIds, CancellationToken cancellationToken)
    {
        WriteCredit("FROM_DEPOSIT", amount, chargeIds);
        return Task.CompletedTask;
    }

    public Task CreditChargeAsync(PatronId patronId, string creditType, decimal amount, int chargeId, string note, CancellationToken cancellationToken)
    {
        WriteCredit(creditType, amount, [chargeId], note);
        return Task.CompletedTask;
    }

    public Task PayChargesAsync(PatronId patronId, decimal amount, IReadOnlyList<int> chargeIds, CancellationToken cancellationToken)
    {
        WriteCredit("PAYMENT", amount, chargeIds);
        return Task.CompletedTask;
    }

    public Task WaiveAsync(PatronId patronId, ChargeId chargeId, decimal amount, string reason, CancellationToken cancellationToken)
    {
        WriteCredit("WRITEOFF", amount, [chargeId.Value], reason);
        return Task.CompletedTask;
    }

    public Task<StoredMembership?> ReadMembershipAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Task.FromResult<StoredMembership?>(new StoredMembership(
            "Tan", "MAIN", PatronTypeId, ExpiryDate, booking, Termination is null ? null : TerminationId, paidFee));

    public Task BookPatronTypeAsync(PatronId patronId, string patronTypeId, DateOnly from, CancellationToken cancellationToken)
    {
        Write(NextType, null, () => booking = new StoredBooking(++lastId, patronTypeId, from));
        return Task.CompletedTask;
    }

    public Task UpdateMembershipAsync(PatronId patronId, StoredMembership stored, MembershipUpdate update, CancellationToken cancellationToken)
    {
        Write(Membership, null, () => (PatronTypeId, ExpiryDate) = (update.CategoryCode, update.ExpiryDate ?? ExpiryDate));
        return Task.CompletedTask;
    }

    public Task RemoveAttributeAsync(PatronId patronId, int attributeId, CancellationToken cancellationToken)
    {
        if (attributeId == TerminationId)
        {
            Write(Rejoined, null, () => Termination = null);
        }
        else
        {
            paidFee = null;
        }

        return Task.CompletedTask;
    }

    public Task AddPaidFeeAsync(PatronId patronId, PaidFee fee, CancellationToken cancellationToken)
    {
        paidFee = new StoredPaidFee(++lastId, fee);
        return Task.CompletedTask;
    }

    public Task<GetPatronResponse?> GetPatronAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Task.FromResult<GetPatronResponse?>(new GetPatronResponse(
            "42", "1043", "Mei Ling", "Tan", null, "2026-12-04", ExpiryDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), PatronTypeId,
            PatronGender.Female, null, null, null, null, null, null, null, null, null, null, Expired: false,
            booking?.PatronTypeId, booking?.From, Termination));

    public Task AddTerminationAsync(
        PatronId patronId,
        DateOnly on,
        TerminationReason reason,
        decimal? donated,
        string? explanation,
        CancellationToken cancellationToken)
    {
        Write(Terminated, null, () => Termination = new PatronTermination(on, reason, explanation, donated));
        return Task.CompletedTask;
    }

    /// <summary>Creates the patron and, as Koha does, the charge of the enrolment fee.</summary>
    public Task<AddPatronGatewayResult> AddPatronAsync(
        NewPatron patron,
        PatronMembership membership,
        PaidFee fee,
        CancellationToken cancellationToken)
    {
        if (Exists)
        {
            return Task.FromResult(AddPatronGatewayResult.Failed(AddPatronOutcome.IdNumberAlreadyRegistered));
        }

        Write(Patron, null, () =>
        {
            Exists = true;
            (PatronTypeId, ExpiryDate, paidFee) = (patron.PatronTypeId, membership.ExpiryDate, new StoredPaidFee(++lastId, fee));
            Charge("ACCOUNT", fee.Fee);
        });
        return Task.FromResult(AddPatronGatewayResult.Added(new AddedPatron(PatronId.TryCreate(42, out var patronId) ? patronId : throw new InvalidOperationException(), "1043", "Mei Ling", "Tan")));
    }

    public Task<EnrolmentFeePayment> RecordEnrolmentFeePaymentAsync(
        PatronId patronId,
        decimal amount,
        IReadOnlyList<int> chargeIds,
        CancellationToken cancellationToken)
    {
        try
        {
            WriteCredit("PAYMENT", amount, chargeIds);
            return Task.FromResult(EnrolmentFeePayment.Recorded);
        }
        catch (KohaFailedException)
        {
            return Task.FromResult(EnrolmentFeePayment.NotConfirmed);
        }
    }

    public async Task<ListedPage<AccountCharge>> ListChargesAsync(PatronId patronId, ListPage page, CancellationToken cancellationToken)
    {
        var all = (await Charges(_ => true)).OrderByDescending(charge => charge.Owed).ThenByDescending(charge => charge.Id).ToList();
        return new ListedPage<AccountCharge>(all.Count, [.. all.Skip((page.Number - 1) * page.Size).Take(page.Size)]);
    }

    public Task<ListedPage<AccountCredit>> ListCreditsAsync(PatronId patronId, ListPage page, CancellationToken cancellationToken) =>
        Task.FromResult(new ListedPage<AccountCredit>(
            credits.Count,
            [.. credits.OrderByDescending(credit => credit.Id).Skip((page.Number - 1) * page.Size).Take(page.Size).Select(ToAccountCredit)]));

    public Task<IReadOnlyList<LoggedMoneyEntry>> ReadEntriesAsync(DateTimeOffset? since, DateTimeOffset? before, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<LoggedMoneyEntry>>(
        [
            .. debits.Select(debit => (debit.Id, debit.Type, debit.Amount))
                .Concat(credits.Select(credit => (credit.Id, credit.Type, credit.Amount)))
                .Where(entry => MoneyEntryTypes.All.Contains(entry.Type))
                .OrderBy(entry => entry.Id)
                .Select(entry => new LoggedMoneyEntry(RecordedAt, entry.Type, entry.Amount, 42)),
        ]);

    public Task<IReadOnlyList<LoggedMoneyEntry>> ReadDepositMovementsAsync(DateTimeOffset? before, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<MoneyPerson>> ReadPatronsAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<MoneyPerson>>([]);

    public Task<IReadOnlyList<AccountCharge>> ListUnreturnedFinesAsync(PatronId patronId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    /// <summary>The note of the one charge of the type given.</summary>
    public string? NoteOf(string type) => debits.Single(debit => debit.Type == type).Note;

    private decimal Charged(string type) => debits.Where(debit => debit.Type == type).Sum(debit => debit.Amount);

    private Task<IReadOnlyList<AccountCharge>> Charges(Func<Debit, bool> wanted) =>
        Task.FromResult<IReadOnlyList<AccountCharge>>(
        [
            .. debits.Where(wanted).Select(debit => new AccountCharge(
                debit.Id, RecordedAt, debit.Type, null, null, null, null, debit.Amount, debit.Owed, null, null, Note: debit.Note)),
        ]);

    private static AccountCredit ToAccountCredit(Credit credit) => new(credit.Id, RecordedAt, credit.Type, credit.Amount, credit.Note);

    private void WriteCredit(string type, decimal amount, IReadOnlyList<int> chargeIds, string? note = null)
    {
        var applied = Faults.GetValueOrDefault(type) != WriteFault.CreditNotApplied;
        Write(type, amount, () =>
        {
            var credit = new Credit(++lastId, type, amount, chargeIds, note) { Unapplied = amount };
            credits.Add(credit);
            if (applied)
            {
                Apply(credit);
            }
        });
    }

    private void Apply(Credit credit) =>
        Apply(credit, credit.ChargeIds.Order().Select(id => debits.Single(debit => debit.Id == id)).Concat(debits));

    private static void Apply(Credit credit, IEnumerable<Debit> inOrder)
    {
        foreach (var debit in inOrder)
        {
            var part = Math.Min(debit.Owed, credit.Unapplied);
            debit.Owed -= part;
            credit.Unapplied -= part;
        }
    }

    private void Write(string name, decimal? amount, Action record)
    {
        // Koha refuses an entry of 0 or less with 400.
        if (amount <= 0m)
        {
            throw KohaFailure.Unavailable();
        }

        var failed = Faults.Remove(name, out var fault);
        if (!failed || fault != WriteFault.Refused)
        {
            record();
            writes.Add(amount is null ? name : FormattableString.Invariant($"{name} {amount:0.00}"));
        }

        if (failed)
        {
            throw KohaFailure.Unavailable();
        }
    }

    private sealed record Debit(int Id, string Type, decimal Amount, string? Note)
    {
        public decimal Owed
        {
            get; set;
        }
    }

    private sealed record Credit(int Id, string Type, decimal Amount, IReadOnlyList<int> ChargeIds, string? Note)
    {
        public decimal Unapplied
        {
            get; set;
        }
    }
}

/// <summary>What the entries of a patron's account add up to.</summary>
/// <param name="Held">The deposit held (brief 060, rule 1).</param>
/// <param name="PaidInCash">The sum of the payments.</param>
/// <param name="HandedBack">The sum of the <c>DEPOSIT_OUT</c> charges.</param>
/// <param name="Donated">The sum of the <c>DONATION</c> charges.</param>
/// <param name="Kept">The sum of the <c>DEPOSIT_KEPT</c> charges.</param>
/// <param name="Owed">What is still owed.</param>
/// <param name="Unapplied">The credit that is not set against a charge.</param>
internal sealed record LedgerTotals(
    decimal Held,
    decimal PaidInCash = 0m,
    decimal HandedBack = 0m,
    decimal Donated = 0m,
    decimal Kept = 0m,
    decimal Owed = 0m,
    decimal Unapplied = 0m);
