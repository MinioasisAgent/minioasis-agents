namespace Minioasis.Application.Loans.Responses;

/// <summary>
/// One current loan (brief 007, part 3). The identifiers are decimal strings, and the dates are calendar dates in the
/// library system's time zone.
/// </summary>
public sealed record LoanResponse(
    string ItemId,
    string? BibliographicRecordId,
    string? Barcode,
    string? Title,
    DateOnly CheckoutDate,
    DateOnly DueDate,
    bool Overdue);
