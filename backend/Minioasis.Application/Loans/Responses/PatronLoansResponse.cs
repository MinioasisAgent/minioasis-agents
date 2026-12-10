namespace Minioasis.Application.Loans.Responses;

/// <summary>
/// A patron's current loans, in the order of brief 007, part 3, rule 9.
/// </summary>
public sealed record PatronLoansResponse(IReadOnlyList<LoanResponse> Loans);
