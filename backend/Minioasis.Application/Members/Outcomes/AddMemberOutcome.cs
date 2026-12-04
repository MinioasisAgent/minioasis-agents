namespace Minioasis.Application.Members.Outcomes;

/// <summary>
/// What can happen when the gateway is asked to create a member.
/// </summary>
public enum AddMemberOutcome
{
    Added = 1,
    IcAlreadyRegistered,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
