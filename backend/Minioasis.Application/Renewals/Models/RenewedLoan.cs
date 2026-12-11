namespace Minioasis.Application.Renewals.Models;

/// <summary>
/// What the library system answered to a renewal: the new due date-time, at the library system's own offset from UTC,
/// and how many times the loan has now been renewed (brief 021, rule 8).
/// </summary>
public sealed record RenewedLoan(DateTimeOffset DueAt, int Renewals);
