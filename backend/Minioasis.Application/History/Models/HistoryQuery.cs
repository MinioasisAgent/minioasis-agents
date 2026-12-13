namespace Minioasis.Application.History.Models;

/// <summary>
/// Which events of the library system's log to read (brief 034, part 3, rules 2 and 3).
/// </summary>
/// <param name="Event">The chosen event, or <c>null</c> for every event.</param>
/// <param name="Since">The first moment, included, or <c>null</c> for no first moment.</param>
/// <param name="Before">The moment that ends the range, not included, or <c>null</c> for no end.</param>
public sealed record HistoryQuery(HistoryEventFilter? Event, DateTimeOffset? Since, DateTimeOffset? Before);
