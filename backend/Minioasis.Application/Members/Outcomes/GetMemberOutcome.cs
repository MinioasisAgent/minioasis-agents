namespace Minioasis.Application.Members.Outcomes;

/// <summary>
/// What can happen when the gateway is asked for a member.
/// </summary>
public enum GetMemberOutcome
{
    Found = 1,
    NotFound,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
