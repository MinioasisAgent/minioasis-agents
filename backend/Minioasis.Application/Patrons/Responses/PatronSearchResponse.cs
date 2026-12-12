namespace Minioasis.Application.Patrons.Responses;

/// <summary>
/// One page of the result of a search: the number of all patrons that match, and the patrons of the page (brief 016,
/// part 3). The page is empty when it lies past the end, and the total is still the number of all matches (rule 5).
/// </summary>
public sealed record PatronSearchResponse(int Total, IReadOnlyList<PatronSummaryResponse> Patrons);
