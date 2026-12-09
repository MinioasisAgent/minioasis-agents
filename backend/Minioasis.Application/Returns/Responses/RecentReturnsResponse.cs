namespace Minioasis.Application.Returns.Responses;

/// <summary>
/// At most <c>20</c> recent returns, newest first, in Koha's order (brief 008, part 3, rule 6).
/// </summary>
public sealed record RecentReturnsResponse(IReadOnlyList<RecentReturnResponse> Returns);
