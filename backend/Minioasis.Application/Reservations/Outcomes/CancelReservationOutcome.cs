namespace Minioasis.Application.Reservations.Outcomes;

/// <summary>
/// What can happen when the gateway is asked to cancel a reservation (brief 023, part 3, rule 7).
/// </summary>
public enum CancelReservationOutcome
{
    Cancelled = 1,
    NotFound,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
