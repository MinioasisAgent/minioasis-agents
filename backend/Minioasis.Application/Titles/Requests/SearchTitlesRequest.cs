namespace Minioasis.Application.Titles.Requests;

/// <summary>
/// The input to search titles: the text, the page number, the page size, and the advanced search as the client sent
/// them, not yet validated (brief 010, part 3; brief 025, part 3). A value is <c>null</c> when it is missing or null.
/// </summary>
public sealed record SearchTitlesRequest(string? Text, int? Page, int? PageSize, TitleAdvancedSearchRequest? Advanced = null);
