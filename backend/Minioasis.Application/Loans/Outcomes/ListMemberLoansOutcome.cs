namespace Minioasis.Application.Loans.Outcomes;

/// <summary>
/// What can happen when the gateway is asked for a member's current loans.
/// </summary>
public enum ListMemberLoansOutcome
{
    Listed = 1,
    MemberNotFound,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
