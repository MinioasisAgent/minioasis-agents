namespace Minioasis.Application.History.Requests;

/// <summary>
/// The input to search the history, as the client sent it, not yet validated (brief 034, part 3, and brief 035, part 3):
/// the events, the order, the dates "from" and "to", the page number, and the page size. A value is <c>null</c> when it
/// is missing or null.
/// </summary>
public sealed record SearchHistoryRequest(
    IReadOnlyList<string?>? Events,
    string? Order,
    string? From,
    string? To,
    int? Page,
    int? PageSize);
