namespace Minioasis.Application.History.Models;

/// <summary>
/// Which events of the library system's log to read, and in which order (brief 034, part 3, rules 2 and 3, and brief
/// 035, part 3).
/// </summary>
/// <param name="Events">The chosen events, each once, in the order of <see cref="HistoryEventFilter"/>; empty for every event.</param>
/// <param name="Order">The order of the events.</param>
/// <param name="Since">The first moment, included, or <c>null</c> for no first moment.</param>
/// <param name="Before">The moment that ends the range, not included, or <c>null</c> for no end.</param>
public sealed record HistoryQuery(
    IReadOnlyList<HistoryEventFilter> Events,
    HistoryOrder Order,
    DateTimeOffset? Since,
    DateTimeOffset? Before);
