namespace Minioasis.Application.Reservations.Outcomes;

/// <summary>
/// What can happen when the gateway is asked for a patron's current reservations.
/// </summary>
public enum ListPatronReservationsOutcome
{
    Listed = 1,
    PatronNotFound,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
