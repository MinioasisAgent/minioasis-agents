using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using System.Globalization;

namespace Minioasis.Application.Tests.Fines.TestDoubles;

/// <summary>A patron's account that answers with what the test sets, and records each call in order.</summary>
internal sealed class FakePatronAccountGateway : IPatronAccountGateway
{
    private readonly List<string> calls = [];

    public PatronAccount Account { get; set; } = AccountOf(5m, 0m);

    public ListedPage<AccountCharge> Charges { get; set; } = new(0, []);

    public ListedPage<AccountCredit> Credits { get; set; } = new(0, []);

    /// <summary>The charge that the read finds, or <see langword="null"/> when the patron has no such charge.</summary>
    public AccountCharge? Charge { get; set; } = ChargeOf("OVERDUE", 1.5m, 1.5m);

    /// <summary>The answer of the read of every owed charge (brief 037, rule 5); one charge of 5.00 unless the test sets it.</summary>
    public IReadOnlyList<AccountCharge> OwedCharges { get; set; } = [ChargeOf("MANUAL", 5m, 5m)];

    /// <summary>The answer of the read of every unreturned fine (brief 051, rule 4); none unless the test sets it.</summary>
    public IReadOnlyList<AccountCharge> UnreturnedFines { get; set; } = [];

    /// <summary>The calls, by their names in <see cref="Calls"/>, that throw the failure given.</summary>
    public Dictionary<string, KohaFailedException> Failures { get; } = [];

    /// <summary>Makes every write (pay, pay charges, and waive) throw the failure given.</summary>
    public void FailWrites(KohaFailedException failure)
    {
        Failures["pay"] = failure;
        Failures["pay charges"] = failure;
        Failures["waive"] = failure;
    }

    /// <summary>The calls in order: account, charges, credits, charge, owed, unreturned, pay, pay charges, and waive.</summary>
    public IReadOnlyList<string> Calls => calls;

    public int Writes => calls.Count(call => call is "pay" or "pay charges" or "waive");

    /// <summary>The charges that the last payment named (brief 037, rule 5).</summary>
    public IReadOnlyList<int>? PaidChargeIds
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
        new(id, DateTimeOffset.Parse("2026-12-11T10:08:42+08:00", CultureInfo.InvariantCulture), type, itemId, null, null, null, amount, owed, status, checkoutId);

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

    public Task<IReadOnlyList<AccountCharge>> ListOwedChargesAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Record("owed", patronId, OwedCharges);

    public Task<IReadOnlyList<AccountCharge>> ListUnreturnedFinesAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        UnreturnedFinesPatrons.Add(patronId);
        return Record("unreturned", patronId, UnreturnedFines);
    }

    public Task PayAsync(PatronId patronId, decimal amount, CancellationToken cancellationToken)
    {
        WrittenAmount = amount;
        return Record("pay", patronId, true);
    }

    public Task PayChargesAsync(
        PatronId patronId,
        decimal amount,
        IReadOnlyList<int> chargeIds,
        CancellationToken cancellationToken)
    {
        WrittenAmount = amount;
        PaidChargeIds = chargeIds;
        return Record("pay charges", patronId, true);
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
