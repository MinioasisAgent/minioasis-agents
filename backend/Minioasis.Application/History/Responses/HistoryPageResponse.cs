namespace Minioasis.Application.History.Responses;

/// <summary>
/// One page of the history, newest first, and the number of all events that match (brief 034, part 3). The page is
/// empty when it lies past the end.
/// </summary>
public sealed record HistoryPageResponse(int Total, IReadOnlyList<HistoryEventResponse> Events);
