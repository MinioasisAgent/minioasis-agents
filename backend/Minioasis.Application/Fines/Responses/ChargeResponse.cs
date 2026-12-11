namespace Minioasis.Application.Fines.Responses;

/// <summary>One charge as the client sees it (brief 022, step 8, and rule 8). Amounts are rounded to two decimal places.</summary>
public sealed record ChargeResponse(
    string Id,
    DateTimeOffset Date,
    string Kind,
    string? ItemId,
    string? Title,
    string? Barcode,
    decimal Amount,
    decimal Owed);
