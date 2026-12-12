namespace Minioasis.Application.Patrons.Outcomes;

/// <summary>
/// What can happen when the gateway is asked to create a patron.
/// </summary>
public enum AddPatronOutcome
{
    Added = 1,
    IcAlreadyRegistered,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
