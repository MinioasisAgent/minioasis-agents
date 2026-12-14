namespace Minioasis.Application.History.Models;

/// <summary>
/// The order of the history (brief 035, step 8): the newest event first, or the oldest event first.
/// </summary>
public enum HistoryOrder
{
    NewestFirst = 1,
    OldestFirst,
}
