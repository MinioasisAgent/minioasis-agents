namespace Minioasis.Application.Loans.Outcomes;

/// <summary>
/// What can happen when the gateway is asked how many renewals a patron type allows.
/// </summary>
public enum GetRenewalsAllowedOutcome
{
    Read = 1,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
