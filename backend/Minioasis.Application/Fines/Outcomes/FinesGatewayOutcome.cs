namespace Minioasis.Application.Fines.Outcomes;

/// <summary>
/// What can happen when a fines gateway reads from or writes to the library system.
/// </summary>
public enum FinesGatewayOutcome
{
    Done = 1,
    ChargeNotFound,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
