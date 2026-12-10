namespace Minioasis.Application.Patrons.Outcomes;

/// <summary>
/// What can happen when the gateway is asked for a patron.
/// </summary>
public enum GetPatronOutcome
{
    Found = 1,
    NotFound,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
