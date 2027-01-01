namespace Minioasis.Application.Fines.Requests;

/// <summary>
/// The input to correct one payment or waiver (brief 061, part 3): the patron number and the credit number as the
/// client sent them, and the reason, the amount, and the amount that the screen showed as correctable, each
/// <c>null</c> when it is missing or null.
/// </summary>
public sealed record CorrectCreditRequest(string? PatronId, string? CreditId, string? Reason, decimal? Amount, decimal? Correctable);
