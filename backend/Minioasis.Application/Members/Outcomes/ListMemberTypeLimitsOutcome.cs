namespace Minioasis.Application.Members.Outcomes;

/// <summary>
/// What can happen when the gateway is asked for the limits of the member types.
/// </summary>
public enum ListMemberTypeLimitsOutcome
{
    Listed = 1,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
