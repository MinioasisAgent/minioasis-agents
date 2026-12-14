namespace Minioasis.Application.History.Models;

/// <summary>
/// The events that staff can choose in the filter "Event" (brief 034, step 4): each event of
/// <see cref="HistoryEventKind"/>, with "Marked lost" and "Marked found" as one choice.
/// </summary>
public enum HistoryEventFilter
{
    CheckedOut = 1,
    Returned,
    Renewed,
    TitleAdded,
    CopyAdded,
    LostOrFound,
    CopyRemoved,
    TitleRemoved,
}
