namespace Minioasis.Application.Fines.Responses;

/// <summary>
/// One credit as the client sees it (brief 022, step 9, and rule 8). The amount is rounded to two decimal places.
/// <paramref name="Reason"/> is why a charge was waived, or <c>null</c> for a waiver without a reason and for every
/// credit that is not a waiver.
/// </summary>
public sealed record CreditResponse(string Id, DateTimeOffset Date, string Kind, decimal Amount, string? Reason);
