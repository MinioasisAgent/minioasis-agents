namespace Minioasis.Application.Loans.Responses;

/// <summary>
/// One current loan (brief 007, part 3). The identifiers are decimal strings. The checkout date is the library system's
/// date-time at its offset from UTC (brief 034, step 6), and the due date is a calendar date in the library system's
/// time zone. <paramref name="Renewals"/> is how often the loan has been renewed (brief 021, rule 9).
/// <paramref name="Lost"/> is whether the copy counts as lost (brief 051, rule 4). <paramref name="LostCharge"/> is what
/// the patron owes when staff mark the loan lost, or <c>null</c> when the copy has no price (brief 039, part 3).
/// </summary>
public sealed record LoanResponse(
    string ItemId,
    string? BibliographicRecordId,
    string? Barcode,
    string? Title,
    DateTimeOffset CheckoutDate,
    DateOnly DueDate,
    bool Overdue,
    int Renewals,
    bool Lost,
    decimal? LostCharge);
