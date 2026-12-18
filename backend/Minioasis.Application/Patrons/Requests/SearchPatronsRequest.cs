namespace Minioasis.Application.Patrons.Requests;

/// <summary>
/// The input to search patrons: the text, the page number, the page size, and the advanced search as the client sent
/// them, not yet validated (brief 006, part 3; brief 016, part 3; brief 025, part 3). A value is <c>null</c> when it
/// is missing or null.
/// </summary>
public sealed record SearchPatronsRequest(string? Text, int? Page, int? PageSize, PatronAdvancedSearchRequest? Advanced = null);
