using Minioasis.Application.Returns.Responses;

namespace Minioasis.Application.Titles.Responses;

/// <summary>
/// One copy of a title as <c>getTitle</c> returns it: its number, as a decimal string, its barcode, its shelf mark, its
/// source (brief 032, rule 5), its price (brief 031, rule 1), its status codes, the borrower of its current loan or
/// <c>null</c>, its checkouts (brief 027, rules 1, 2, and 5), the day the library system added it, and the time of its
/// last change at the library system's offset from UTC (brief 034, decision 4).
/// </summary>
public sealed record CopyResponse(
    string Id,
    string? Barcode,
    string? ShelfMark,
    ListValueResponse? Source,
    decimal? Price,
    IReadOnlyList<string> Status,
    ReturnPersonResponse? Borrower,
    int CheckoutCount,
    DateOnly? LastCheckout,
    DateOnly? DateAdded,
    DateTimeOffset? LastModified);
