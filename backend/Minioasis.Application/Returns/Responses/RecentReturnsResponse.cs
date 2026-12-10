namespace Minioasis.Application.Returns.Responses;

/// <summary>
/// One page of the recent returns, newest first, in Koha's order, and the number of all returned loans (brief 016,
/// part 3, rule 6). The page is empty when it lies past the end.
/// </summary>
public sealed record RecentReturnsResponse(int Total, IReadOnlyList<RecentReturnResponse> Returns);
