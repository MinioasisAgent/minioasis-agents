namespace Minioasis.Application.Fines.Responses;

/// <summary>
/// One charge as the client sees it (brief 022, step 8, and rule 8). Amounts are rounded to two decimal places.
/// <paramref name="Deferred"/> says whether staff deferred it, and is false for a settled charge (brief 030, rule 5).
/// <paramref name="StillOnLoan"/> says whether it is the fine of a book still on loan (brief 037, rule 2).
/// <paramref name="TitleId"/> is the title of the charge's item, or <c>null</c> exactly when <paramref name="Title"/> is (brief 052, rule 1).
/// </summary>
public sealed record ChargeResponse(
    string Id,
    DateTimeOffset Date,
    string Kind,
    string? ItemId,
    string? TitleId,
    string? Title,
    string? Barcode,
    decimal Amount,
    decimal Owed,
    bool Deferred,
    bool StillOnLoan);
