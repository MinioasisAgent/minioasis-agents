namespace Minioasis.Application.History.Requests;

/// <summary>
/// The input to search the history, as the client sent it, not yet validated (brief 034, part 3, and brief 035, part 3):
/// the events, the order, the dates "from" and "to", each a string or <c>null</c>, the page number, and the page size.
/// </summary>
public sealed record SearchHistoryRequest(
    IReadOnlyList<string> Events,
    string Order,
    string? From,
    string? To,
    int Page,
    int PageSize)
{
    /// <summary>
    /// A body that is not a JSON object, or that misses a field or holds one of the wrong type.
    /// </summary>
    public static SearchHistoryRequest Malformed { get; } = new([], string.Empty, null, null, 0, 0) { IsMalformed = true };

    public bool IsMalformed
    {
        get; private init;
    }
}
