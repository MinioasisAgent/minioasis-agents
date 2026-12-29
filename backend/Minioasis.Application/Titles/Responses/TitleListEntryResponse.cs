namespace Minioasis.Application.Titles.Responses;

/// <summary>
/// One title in the titles list, the schema <c>TitleListEntry</c> of <c>contracts/minioasis.openapi.json</c>
/// (briefs 010 and 027, part 3).
/// </summary>
/// <param name="OnShelfCount">
/// The number of copies that are on the shelf (brief 010, part 3, rule 7). <c>searchTitles</c> always gives it. It is
/// <c>null</c> only for a caller that asked for no such count.
/// </param>
public sealed record TitleListEntryResponse(
    string Id,
    string? Title,
    string? Author,
    string? Isbn,
    string? MaterialTypeName,
    int CopyCount,
    int? OnShelfCount,
    DateTimeOffset? LastModified,
    int CheckoutCount,
    DateOnly? LastCheckout);
