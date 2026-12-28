namespace Minioasis.Application.Memberships.Models;

/// <summary>
/// What a patron last paid for a membership (brief 029, rule 11, and decision 8).
/// </summary>
/// <param name="PatronTypeId">The code of the patron type that the patron paid for.</param>
/// <param name="Fee">The enrolment fee of that type on the day of the payment, which is 0 for a free type.</param>
public sealed record PaidFee(string PatronTypeId, decimal Fee);
