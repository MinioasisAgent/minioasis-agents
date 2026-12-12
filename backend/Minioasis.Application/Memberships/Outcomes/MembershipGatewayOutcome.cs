namespace Minioasis.Application.Memberships.Outcomes;

/// <summary>
/// What can happen when the membership gateway reads or writes.
/// </summary>
public enum MembershipGatewayOutcome
{
    Done = 1,

    /// <summary>The library system has no patron with this number. Only a read answers it.</summary>
    NotFound,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
