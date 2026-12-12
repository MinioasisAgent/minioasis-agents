namespace Minioasis.Application.Loans.Responses;

/// <summary>
/// A patron's current loans, in the order of brief 007, part 3, rule 9, and how many renewals the patron's type allows,
/// or <c>null</c> when the library system holds no usable number (brief 021, rule 10).
/// </summary>
public sealed record PatronLoansResponse(IReadOnlyList<LoanResponse> Loans, int? RenewalsAllowed);
