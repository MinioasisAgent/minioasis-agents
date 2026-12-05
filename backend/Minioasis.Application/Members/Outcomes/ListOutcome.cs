namespace Minioasis.Application.Members.Outcomes;

/// <summary>
/// What can happen when the gateway is asked for one of the lists that the member capability reads.
/// </summary>
public enum ListOutcome
{
    Listed = 1,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
