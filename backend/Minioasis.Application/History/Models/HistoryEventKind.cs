namespace Minioasis.Application.History.Models;

/// <summary>
/// The events of the history (brief 034, step 3, and part 3, rule 3; brief 055, rule 4).
/// </summary>
public enum HistoryEventKind
{
    CheckedOut = 1,
    Returned,
    Renewed,
    TitleAdded,
    CopyAdded,
    MarkedLost,
    MarkedFound,
    Withdrawn,
    PutBack,
    CopyRemoved,
    TitleRemoved,
}
