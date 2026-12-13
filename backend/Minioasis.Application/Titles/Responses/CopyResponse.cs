namespace Minioasis.Application.Titles.Responses;

/// <summary>
/// One copy of a title as <c>getTitle</c> returns it: its number, as a decimal string, its barcode, its shelf mark, its
/// source (brief 026), its price (brief 031, rule 1), its status codes, and its checkouts (brief 027, rules 1 and 2).
/// </summary>
public sealed record CopyResponse(
    string Id,
    string? Barcode,
    string? ShelfMark,
    string? Source,
    decimal? Price,
    IReadOnlyList<string> Status,
    int CheckoutCount,
    DateOnly? LastCheckout);
