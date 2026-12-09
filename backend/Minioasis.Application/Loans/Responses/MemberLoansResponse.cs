namespace Minioasis.Application.Loans.Responses;

/// <summary>
/// A member's current loans, in the order of brief 007, part 3, rule 9.
/// </summary>
public sealed record MemberLoansResponse(IReadOnlyList<LoanResponse> Loans);
