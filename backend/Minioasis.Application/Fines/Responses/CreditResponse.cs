namespace Minioasis.Application.Fines.Responses;

/// <summary>One credit as the client sees it (brief 022, step 9, and rule 8). The amount is rounded to two decimal places.</summary>
public sealed record CreditResponse(string Id, DateTimeOffset Date, string Kind, decimal Amount);
