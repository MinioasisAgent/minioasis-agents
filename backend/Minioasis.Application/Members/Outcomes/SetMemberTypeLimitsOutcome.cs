namespace Minioasis.Application.Members.Outcomes;

/// <summary>
/// What can happen when the gateway is asked to set the limits of a member type.
/// </summary>
public enum SetMemberTypeLimitsOutcome
{
    Set = 1,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
