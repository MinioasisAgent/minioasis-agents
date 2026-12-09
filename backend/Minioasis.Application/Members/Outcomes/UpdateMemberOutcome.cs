namespace Minioasis.Application.Members.Outcomes;

/// <summary>
/// What can happen when the gateway is asked to change a member (brief 009, part 3, rule 7).
/// </summary>
public enum UpdateMemberOutcome
{
    Updated = 1,
    IcAlreadyRegistered,
    NotFound,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
