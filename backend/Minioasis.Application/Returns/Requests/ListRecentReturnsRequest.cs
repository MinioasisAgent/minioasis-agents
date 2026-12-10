namespace Minioasis.Application.Returns.Requests;

/// <summary>
/// The input to list the recent returns: the query parameters <c>page</c> and <c>pageSize</c> as the client sent
/// them, not yet validated (brief 016, part 3, rule 6). Each is <c>null</c> when the client did not send it.
/// </summary>
public sealed record ListRecentReturnsRequest(string? Page, string? PageSize);
