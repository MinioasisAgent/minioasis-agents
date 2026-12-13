namespace Minioasis.Application.Loans.Responses;

/// <summary>
/// One current loan (brief 007, part 3). The identifiers are decimal strings, and the dates are calendar dates in the
/// library system's time zone. <paramref name="Renewals"/> is how often the loan has been renewed (brief 021, rule 9).
/// <paramref name="Lost"/> is whether the copy counts as lost (brief 031, rule 5).
/// </summary>
public sealed record LoanResponse(
    string ItemId,
    string? BibliographicRecordId,
    string? Barcode,
    string? Title,
    DateOnly CheckoutDate,
    DateOnly DueDate,
    bool Overdue,
    int Renewals,
    bool Lost);
