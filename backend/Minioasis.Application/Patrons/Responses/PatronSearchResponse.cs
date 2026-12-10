namespace Minioasis.Application.Patrons.Responses;

/// <summary>
/// The result of a search: the number of all patrons that match, and at most the first 50 of them (brief 006, part 3).
/// </summary>
public sealed record PatronSearchResponse(int Total, IReadOnlyList<PatronSummaryResponse> Patrons);
