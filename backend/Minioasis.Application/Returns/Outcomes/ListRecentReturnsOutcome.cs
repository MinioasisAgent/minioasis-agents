namespace Minioasis.Application.Returns.Outcomes;

/// <summary>
/// What can happen when the gateway is asked for the recent returns.
/// </summary>
public enum ListRecentReturnsOutcome
{
    Listed = 1,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
