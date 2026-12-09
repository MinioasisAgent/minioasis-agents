namespace Minioasis.Application.Titles.Responses;

/// <summary>
/// One title in the list of the titles added last.
/// </summary>
public sealed record RecentTitleResponse(string Id, string? Title, string? Author, string? Isbn);
