using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using System.Globalization;

namespace Minioasis.Application.Tests.Fines.TestDoubles;

/// <summary>A patron's account that answers with what the test sets, and records each call in order.</summary>
/// <param name="log">The list that the calls are added to, so that a test can share it with another double; a new one unless given.</param>
internal sealed class FakePatronAccountGateway(List<string>? log = null) : IPatronAccountGateway
{
    /// <summary>The number of the first charge that <see cref="AddChargeAsync"/> records; the next ones count up from it.</summary>
    public const int FirstAddedCharge = 458;

    private static readonly DateTimeOffset RecordedAt = DateTimeOffset.Parse("2026-12-11T10:08:42+08:00", CultureInfo.InvariantCulture);

    private readonly List<string> calls = log ?? [];

    public PatronAccount Account { get; set; } = AccountOf(5m, 0m);

    public ListedPage<AccountCharge> Charges { get; set; } = new(0, []);

    public ListedPage<AccountCredit> Credits { get; set; } = new(0, []);

    /// <summary>The charge that the read finds, or <see langword="null"/> when the patron has no such charge.</summary>
    public AccountCharge? Charge { get; set; } = ChargeOf("OVERDUE", 1.5m, 1.5m);

    /// <summary>The credit that the read finds, or <see langword="null"/> when the patron has no such credit.</summary>
    public AccountCredit? Credit
    {
        get; set;
    }

    /// <summary>The credits of a correction, in order, also when the write failed (brief 061, rule 3).</summary>
    public List<(string CreditType, decimal Amount, int ChargeId, string Note)> Credited { get; } = [];

    /// <summary>The answer of the read of every owed charge (brief 037, rule 5); one charge of 5.00 unless the test sets it.</summary>
    public IReadOnlyList<AccountCharge> OwedCharges { get; set; } = [ChargeOf("MANUAL", 5m, 5m)];

    /// <summary>The answer of the read of every unreturned fine (brief 051, rule 4); none unless the test sets it.</summary>
    public IReadOnlyList<AccountCharge> UnreturnedFines { get; set; } = [];

    /// <summary>The calls, by their names in <see cref="Calls"/>, that throw the failure given.</summary>
    public Dictionary<string, KohaFailedException> Failures { get; } = [];

    /// <summary>The answer of the read of every deposit charge and correcting charge (brief 060, rule 1; brief 061, rule 2); none unless the test sets it.</summary>
    public IReadOnlyList<AccountCharge> DepositCharges { get; set; } = [];

    /// <summary>The answer of the read of every credit taken from the deposit and correcting credit (brief 060, rule 1; brief 061, rule 2); none unless the test sets it.</summary>
    public IReadOnlyList<AccountCredit> TakenFromDeposit { get; set; } = [];

    /// <summary>Makes every write throw the failure given.</summary>
    public void FailWrites(KohaFailedException failure)
    {
        foreach (var write in new[] { "add charge", "take", "credit charge", "pay", "waive" })
        {
            Failures[write] = failure;
        }
    }

    /// <summary>
    /// The calls in order: account, charges, credits, charge, credit, owed, unreturned, deposits, taken, add charge,
    /// take, credit charge, pay, and waive.
    /// </summary>
    public IReadOnlyList<string> Calls => calls;

    public int Writes => calls.Count(call => call is "add charge" or "take" or "credit charge" or "pay" or "waive");

    /// <summary>The charges that were added, in order, also when the write failed (brief 060, part 3).</summary>
    public List<(string DebitType, decimal Amount, string? Note)> Added { get; } = [];

    /// <summary>Gives the patron a deposit of <paramref name="held"/>, collected and paid.</summary>
    public void HoldDeposit(decimal held) => DepositCharges = held == 0m ? [] : [ChargeOf("DEPOSIT", held, 0m, id: 90)];

    /// <summary>The charges that the last payment named (brief 037, rule 5).</summary>
    public IReadOnlyList<int>? PaidChargeIds
    {
        get; private set;
    }

    /// <summary>The last credit taken from the deposit: its amount, and the charges that it named (brief 060, rules 3 and 5).</summary>
    public (decimal Amount, IReadOnlyList<int> ChargeIds)? Taken
    {
        get; private set;
    }

    /// <summary>The patron of each read of the unreturned fines, in order.</summary>
    public List<PatronId> UnreturnedFinesPatrons { get; } = [];

    public PatronId? LastPatronId
    {
        get; private set;
    }

    public ListPage? LastPage
    {
        get; private set;
    }

    public ChargeId? LastChargeId
    {
        get; private set;
    }

    public decimal? WrittenAmount
    {
        get; private set;
    }

    /// <summary>The reason that the last waiver carried (brief 022, rule 5).</summary>
    public string? WaiverReason
    {
        get; private set;
    }

    /// <summary>An account whose balance is what is owed minus the credit, unless the test names it.</summary>
    public static PatronAccount AccountOf(decimal owed, decimal credit, decimal? balance = null, IReadOnlyList<OwedCharge>? owedCharges = null) =>
        new(owed, credit, balance ?? owed - credit, owedCharges ?? []);

    /// <summary>A charge; with <paramref name="checkoutId"/> and the status <c>UNRETURNED</c> it is still on loan (brief 037, rule 2).</summary>
    public static AccountCharge ChargeOf(
        string? type,
        decimal amount,
        decimal owed,
        int id = 153,
        int? itemId = null,
        string? status = null,
        int? checkoutId = null) =>
        new(id, RecordedAt, type, itemId, null, null, null, amount, owed, status, checkoutId);

    /// <summary>The fine of a book still on loan: type <c>OVERDUE</c>, status <c>UNRETURNED</c>, and a loan (brief 037, rule 2).</summary>
    public static AccountCharge GrowingFineOf(decimal amount, decimal owed, int id, int checkoutId) =>
        ChargeOf("OVERDUE", amount, owed, id, status: "UNRETURNED", checkoutId: checkoutId);

    public Task<PatronAccount> ReadAccountAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Record("account", patronId, Account);

    public Task<ListedPage<AccountCharge>> ListChargesAsync(PatronId patronId, ListPage page, CancellationToken cancellationToken)
    {
        LastPage = page;
        return Record("charges", patronId, Charges);
    }

    public Task<ListedPage<AccountCredit>> ListCreditsAsync(PatronId patronId, ListPage page, CancellationToken cancellationToken)
    {
        LastPage = page;
        return Record("credits", patronId, Credits);
    }

    public Task<AccountCharge?> ReadChargeAsync(PatronId patronId, ChargeId chargeId, CancellationToken cancellationToken)
    {
        LastChargeId = chargeId;
        return Record("charge", patronId, Charge);
    }

    public Task<AccountCredit?> ReadCreditAsync(PatronId patronId, ChargeId creditId, CancellationToken cancellationToken)
    {
        LastChargeId = creditId;
        return Record("credit", patronId, Credit);
    }

    public Task CreditChargeAsync(PatronId patronId, string creditType, decimal amount, int chargeId, string note, CancellationToken cancellationToken)
    {
        Credited.Add((creditType, amount, chargeId, note));
        return Record("credit charge", patronId, true);
    }

    public Task<IReadOnlyList<AccountCharge>> ListOwedChargesAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Record("owed", patronId, OwedCharges);

    public Task<IReadOnlyList<AccountCharge>> ListUnreturnedFinesAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        UnreturnedFinesPatrons.Add(patronId);
        return Record("unreturned", patronId, UnreturnedFines);
    }

    public Task<IReadOnlyList<AccountCharge>> ListLedgerChargesAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Record("deposits", patronId, DepositCharges);

    public Task<IReadOnlyList<AccountCredit>> ListLedgerCreditsAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Record("taken", patronId, TakenFromDeposit);

    public Task<int> AddChargeAsync(PatronId patronId, string debitType, decimal amount, string? note, CancellationToken cancellationToken)
    {
        Added.Add((debitType, amount, note));
        return Record("add charge", patronId, FirstAddedCharge + Added.Count - 1);
    }

    public Task TakeFromDepositAsync(PatronId patronId, decimal amount, IReadOnlyList<int> chargeIds, CancellationToken cancellationToken)
    {
        Taken = (amount, chargeIds);
        return Record("take", patronId, true);
    }

    public Task PayChargesAsync(
        PatronId patronId,
        decimal amount,
        IReadOnlyList<int> chargeIds,
        CancellationToken cancellationToken)
    {
        WrittenAmount = amount;
        PaidChargeIds = chargeIds;
        return Record("pay", patronId, true);
    }

    public Task WaiveAsync(PatronId patronId, ChargeId chargeId, decimal amount, string reason, CancellationToken cancellationToken)
    {
        LastChargeId = chargeId;
        WrittenAmount = amount;
        WaiverReason = reason;
        return Record("waive", patronId, true);
    }

    private Task<T> Record<T>(string call, PatronId patronId, T answer)
    {
        calls.Add(call);
        LastPatronId = patronId;
        return Failures.TryGetValue(call, out var failure) ? Task.FromException<T>(failure) : Task.FromResult(answer);
    }
}
