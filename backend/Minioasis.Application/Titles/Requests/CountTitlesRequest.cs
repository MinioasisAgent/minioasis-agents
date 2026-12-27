namespace Minioasis.Application.Titles.Requests;

/// <summary>
/// The input to count titles, the schema <c>TitleCountRequest</c>: the text and the advanced search as the client sent
/// them, not yet validated (brief 010, part 3, rule 6). A value is <c>null</c> when it is missing or null.
/// </summary>
public sealed record CountTitlesRequest(string? Text, TitleAdvancedSearchRequest? Advanced = null);
