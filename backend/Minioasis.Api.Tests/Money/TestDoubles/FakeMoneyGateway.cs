using Minioasis.Application.Money.Abstractions;
using Minioasis.Application.Money.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Api.Tests.Money.TestDoubles;

/// <summary>The money gateway, answering with what the test sets and recording each call.</summary>
internal sealed class FakeMoneyGateway : IMoneyGateway
{
    public IReadOnlyList<LoggedMoneyEntry> Log { get; set; } = [];

    public IReadOnlyList<MoneyPerson> Patrons { get; set; } = [];

    public KohaFailedException? Failure
    {
        get; set;
    }

    public int Calls
    {
        get; private set;
    }

    public DateTimeOffset? Since
    {
        get; private set;
    }

    public DateTimeOffset? Before
    {
        get; private set;
    }

    public Task<IReadOnlyList<LoggedMoneyEntry>> ReadEntriesAsync(DateTimeOffset? since, DateTimeOffset? before, CancellationToken cancellationToken)
    {
        (Since, Before) = (since, before);
        return Answer(Log);
    }

    public Task<IReadOnlyList<LoggedMoneyEntry>> ReadDepositMovementsAsync(DateTimeOffset? before, CancellationToken cancellationToken)
    {
        Before = before;
        return Answer<IReadOnlyList<LoggedMoneyEntry>>([.. Log.Where(entry => MoneyEntryTypes.DepositMovements.Contains(entry.Type))]);
    }

    public Task<IReadOnlyList<MoneyPerson>> ReadPatronsAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken) => Answer(Patrons);

    private Task<T> Answer<T>(T answer)
    {
        Calls++;
        return Failure is null ? Task.FromResult(answer) : Task.FromException<T>(Failure);
    }
}
