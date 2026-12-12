namespace Minioasis.Application.Loans.Outcomes;

/// <summary>
/// What can happen when the gateway is asked for a patron's current loans.
/// </summary>
public enum ListPatronLoansOutcome
{
    Listed = 1,
    PatronNotFound,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
