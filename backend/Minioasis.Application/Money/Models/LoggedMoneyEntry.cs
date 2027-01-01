namespace Minioasis.Application.Money.Models;

/// <summary>
/// One money entry as the library system's log records it (brief 061, rule 7).
/// </summary>
/// <param name="At">The time of the log row, at the offset from UTC that the library system gave.</param>
/// <param name="Type">Koha's type of the entry, one of <see cref="MoneyEntryTypes.All"/>.</param>
/// <param name="Amount">The amount as a positive number, not rounded.</param>
/// <param name="PatronNumber">The number of the patron, whom the library system may no longer hold.</param>
public sealed record LoggedMoneyEntry(DateTimeOffset At, string Type, decimal Amount, int PatronNumber);
