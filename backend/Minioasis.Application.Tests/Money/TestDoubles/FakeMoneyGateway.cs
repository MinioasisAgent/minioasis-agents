using Minioasis.Application.History.Models;
using Minioasis.Application.Money.Abstractions;
using Minioasis.Application.Money.Models;
using Minioasis.Application.Shared.Errors;
using System.Globalization;

namespace Minioasis.Application.Tests.Money.TestDoubles;

/// <summary>The money log of Koha in memory. It answers as <see cref="IMoneyGateway"/> says, and records each read.</summary>
internal sealed class FakeMoneyGateway : IMoneyGateway
{
    private readonly List<LoggedMoneyEntry> log = [];

    /// <summary>The patrons that Koha still holds, with their balances.</summary>
    public Dictionary<int, decimal> Patrons { get; } = [];

    public List<string> Calls { get; } = [];

    public KohaFailedException? Failure
    {
        get; set;
    }

    /// <summary>The call that throws <see cref="Failure"/>.</summary>
    public string? FailingCall
    {
        get; set;
    }

    /// <summary>Records an entry; <paramref name="at"/> is a time with its offset, and entries are added in order of time.</summary>
    public FakeMoneyGateway With(string at, string type, decimal amount, int patron = 42)
    {
        log.Add(new LoggedMoneyEntry(DateTimeOffset.Parse(at, CultureInfo.InvariantCulture), type, amount, patron));
        return this;
    }

    public Task<IReadOnlyList<LoggedMoneyEntry>> ReadEntriesAsync(DateTimeOffset? since, DateTimeOffset? before, CancellationToken cancellationToken) =>
        Answer<IReadOnlyList<LoggedMoneyEntry>>(
            $"entries {Text(since)} to {Text(before)}",
            [
                .. log.Where(entry => (before is null || entry.At < before)
                    && (since is null || entry.At >= since || MoneyEntryTypes.DepositMovements.Contains(entry.Type))),
            ]);

    public Task<IReadOnlyList<LoggedMoneyEntry>> ReadDepositMovementsAsync(DateTimeOffset? before, CancellationToken cancellationToken) =>
        Answer<IReadOnlyList<LoggedMoneyEntry>>(
            $"deposits to {Text(before)}",
            [.. log.Where(entry => (before is null || entry.At < before) && MoneyEntryTypes.DepositMovements.Contains(entry.Type))]);

    public Task<IReadOnlyList<MoneyPerson>> ReadPatronsAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken) =>
        Answer<IReadOnlyList<MoneyPerson>>(
            $"patrons {string.Join(",", numbers)}",
            [
                .. Patrons.Where(patron => numbers.Contains(patron.Key))
                    .Select(patron => new MoneyPerson(new HistoryPerson(patron.Key, $"C{patron.Key}", "Patron", $"{patron.Key}"), patron.Value)),
            ]);

    private static string Text(DateTimeOffset? moment) => moment?.ToString("yyyy-MM-ddTHH:mmzzz", CultureInfo.InvariantCulture) ?? "-";

    private Task<T> Answer<T>(string call, T answer)
    {
        Calls.Add(call);
        return Failure is not null && call.StartsWith(FailingCall!, StringComparison.Ordinal) ? Task.FromException<T>(Failure) : Task.FromResult(answer);
    }
}
