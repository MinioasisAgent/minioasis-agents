namespace Minioasis.Application.Fines.Responses;

/// <summary>
/// One charge as the client sees it (brief 022, step 8, and rule 8). Amounts are rounded to two decimal places.
/// <paramref name="Deferred"/> says whether staff deferred it, and is false for a settled charge (brief 030, rule 5).
/// </summary>
public sealed record ChargeResponse(
    string Id,
    DateTimeOffset Date,
    string Kind,
    string? ItemId,
    string? Title,
    string? Barcode,
    decimal Amount,
    decimal Owed,
    bool Deferred);
