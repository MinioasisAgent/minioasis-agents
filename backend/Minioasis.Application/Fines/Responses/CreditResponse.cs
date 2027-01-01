namespace Minioasis.Application.Fines.Responses;

/// <summary>
/// One credit as the client sees it (brief 022, step 9, and rule 8). The amount is rounded to two decimal places.
/// <paramref name="Reason"/> is why a charge was waived, or the note of a correcting credit (brief 061, rule 2), or
/// <c>null</c>. <paramref name="Correctable"/> is the amount that can still be corrected (brief 061, rule 1).
/// </summary>
public sealed record CreditResponse(string Id, DateTimeOffset Date, string Kind, decimal Amount, string? Reason, decimal Correctable);
