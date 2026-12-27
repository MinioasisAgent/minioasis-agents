namespace Minioasis.Application.Titles.Responses;

/// <summary>The number of titles that a title search matches, the schema <c>TitleCount</c> (brief 010, part 3, rule 6).</summary>
/// <param name="Total">The number of matching titles over all pages.</param>
public sealed record TitleCountResponse(int Total);
