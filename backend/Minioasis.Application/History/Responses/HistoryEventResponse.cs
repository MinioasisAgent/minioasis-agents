using Minioasis.Application.History.Models;

namespace Minioasis.Application.History.Responses;

/// <summary>
/// One event of the history (brief 034, part 3, rules 3 and 4). <paramref name="At"/> keeps the library system's offset
/// from UTC. Each other value is <c>null</c> when the event names none or it is not known.
/// </summary>
public sealed record HistoryEventResponse(
    DateTimeOffset At,
    HistoryEventKind Kind,
    string? TitleId,
    string? Title,
    string? Barcode,
    HistoryPatronResponse? Patron);
