namespace Minioasis.Application.Titles.Responses;

/// <summary>
/// One title in the titles list, the schema <c>TitleListEntry</c> of <c>contracts/minioasis.openapi.json</c>
/// (briefs 010 and 027, part 3).
/// </summary>
public sealed record TitleListEntryResponse(
    string Id,
    string? Title,
    string? Author,
    string? Isbn,
    string? MaterialTypeName,
    int CopyCount,
    DateTimeOffset? LastModified,
    int CheckoutCount,
    DateOnly? LastCheckout);
