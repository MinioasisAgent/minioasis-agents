using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Outcomes;
using Minioasis.Application.Fines.Results;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Models;
using System.Globalization;

namespace Minioasis.Application.Tests.Fines.TestDoubles;

/// <summary>A patron's account that answers with what the test sets, and records each call in order.</summary>
internal sealed class FakePatronAccountGateway : IPatronAccountGateway
{
    private readonly List<string> calls = [];

    public FinesGatewayResult<PatronAccount> Account { get; set; } = FinesGatewayResult<PatronAccount>.Read(AccountOf(5m, 0m));

    public FinesGatewayResult<AccountPage<AccountCharge>> Charges
    {
        get; set;
    } =
        FinesGatewayResult<AccountPage<AccountCharge>>.Read(new AccountPage<AccountCharge>(0, []));

    public FinesGatewayResult<AccountPage<AccountCredit>> Credits
    {
        get; set;
    } =
        FinesGatewayResult<AccountPage<AccountCredit>>.Read(new AccountPage<AccountCredit>(0, []));

    public FinesGatewayResult<AccountCharge> Charge { get; set; } = FinesGatewayResult<AccountCharge>.Read(ChargeOf("OVERDUE", 1.5m, 1.5m));

    public FinesGatewayOutcome WriteOutcome { get; set; } = FinesGatewayOutcome.Done;

    /// <summary>The calls in order: account, charges, credits, charge, pay, and waive.</summary>
    public IReadOnlyList<string> Calls => calls;

    public int Writes => calls.Count(call => call is "pay" or "waive");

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

    /// <summary>An account whose balance is what is owed minus the credit, unless the test names it.</summary>
    public static PatronAccount AccountOf(decimal owed, decimal credit, decimal? balance = null, IReadOnlyDictionary<int, decimal>? owedCharges = null) =>
        new(owed, credit, balance ?? owed - credit, owedCharges ?? new Dictionary<int, decimal>());

    public static AccountCharge ChargeOf(string? type, decimal amount, decimal owed, int id = 153, int? itemId = null) =>
        new(id, DateTimeOffset.Parse("2026-12-11T10:08:42+08:00", CultureInfo.InvariantCulture), type, itemId, null, null, amount, owed);

    public Task<FinesGatewayResult<PatronAccount>> ReadAccountAsync(PatronId patronId, CancellationToken cancellationToken) =>
        Record("account", patronId, Account);

    public Task<FinesGatewayResult<AccountPage<AccountCharge>>> ListChargesAsync(PatronId patronId, ListPage page, CancellationToken cancellationToken)
    {
        LastPage = page;
        return Record("charges", patronId, Charges);
    }

    public Task<FinesGatewayResult<AccountPage<AccountCredit>>> ListCreditsAsync(PatronId patronId, ListPage page, CancellationToken cancellationToken)
    {
        LastPage = page;
        return Record("credits", patronId, Credits);
    }

    public Task<FinesGatewayResult<AccountCharge>> ReadChargeAsync(PatronId patronId, ChargeId chargeId, CancellationToken cancellationToken)
    {
        LastChargeId = chargeId;
        return Record("charge", patronId, Charge);
    }

    public Task<FinesGatewayOutcome> PayAsync(PatronId patronId, decimal amount, CancellationToken cancellationToken)
    {
        WrittenAmount = amount;
        return Record("pay", patronId, WriteOutcome);
    }

    public Task<FinesGatewayOutcome> WaiveAsync(PatronId patronId, ChargeId chargeId, decimal amount, CancellationToken cancellationToken)
    {
        LastChargeId = chargeId;
        WrittenAmount = amount;
        return Record("waive", patronId, WriteOutcome);
    }

    private Task<T> Record<T>(string call, PatronId patronId, T answer)
    {
        calls.Add(call);
        LastPatronId = patronId;
        return Task.FromResult(answer);
    }
}
