namespace Minioasis.Application.Shared.Outcomes;

/// <summary>
/// What can happen when the gateway is asked for one of the lists that the patron capability reads.
/// </summary>
public enum ListOutcome
{
    Listed = 1,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
