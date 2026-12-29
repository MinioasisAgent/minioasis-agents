namespace Minioasis.Application.Fines.Models;

/// <summary>
/// One credit on a patron's account: a payment, a waiver, or another Koha credit.
/// </summary>
/// <param name="Id">Koha's account line number.</param>
/// <param name="Date">When the library system recorded the credit, at its own offset from UTC.</param>
/// <param name="CreditType">Koha's credit type, such as <c>PAYMENT</c>, or <c>null</c> when Koha sends none.</param>
/// <param name="Amount">The amount of the credit as a positive number, not rounded.</param>
/// <param name="Note">Koha's internal note of the credit as Koha holds it, or <c>null</c> when Koha sends none.</param>
public sealed record AccountCredit(int Id, DateTimeOffset Date, string? CreditType, decimal Amount, string? Note);
