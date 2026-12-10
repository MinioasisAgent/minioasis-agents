namespace Minioasis.Application.Patrons.Outcomes;

/// <summary>
/// What can happen when the gateway is asked to change a patron (brief 009, part 3, rule 7).
/// </summary>
public enum UpdatePatronOutcome
{
    Updated = 1,
    IcAlreadyRegistered,
    NotFound,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
