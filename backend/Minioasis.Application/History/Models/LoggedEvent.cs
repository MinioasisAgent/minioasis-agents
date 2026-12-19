namespace Minioasis.Application.History.Models;

/// <summary>
/// One event as the library system's log records it (brief 034, part 3, "Which log rows are events").
/// </summary>
/// <param name="At">The time of the event, at the offset from UTC that the library system gave.</param>
/// <param name="Kind">The event.</param>
/// <param name="CopyNumber">
/// The number of the copy of a loan, a return, a renewal, an added copy, or a copy marked lost or found, or
/// <c>null</c> when the event names none or it cannot be read.
/// </param>
/// <param name="TitleNumber">
/// The number of an added title, or the title number in the removal of a copy, or <c>null</c>.
/// </param>
/// <param name="PatronNumber">The number of the patron of a loan, a return, or a renewal, or <c>null</c>.</param>
/// <param name="RemovedBarcode">The barcode in the removal of a copy, or <c>null</c>.</param>
/// <param name="RemovedTitle">The title, <c>245 $a</c>, in the removal of a title, or <c>null</c>.</param>
public sealed record LoggedEvent(
    DateTimeOffset At,
    HistoryEventKind Kind,
    int? CopyNumber = null,
    int? TitleNumber = null,
    int? PatronNumber = null,
    string? RemovedBarcode = null,
    string? RemovedTitle = null);
