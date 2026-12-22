namespace Minioasis.Application.History.Requests;

/// <summary>
/// The input to search the history, as the client sent it, not yet validated (brief 034, part 3, brief 035, part 3,
/// brief 049, part 3, and brief 053, part 3): the events, the order, the dates "from" and "to", the card number, the page
/// number, the page size, the words of a title, and a barcode. A value is <c>null</c> when it is missing or null.
/// </summary>
public sealed record SearchHistoryRequest(
    IReadOnlyList<string?>? Events,
    string? Order,
    string? From,
    string? To,
    string? CardNumber,
    int? Page,
    int? PageSize,
    string? Title = null,
    string? Barcode = null);
