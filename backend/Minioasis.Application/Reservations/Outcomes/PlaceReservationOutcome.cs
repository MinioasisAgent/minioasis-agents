namespace Minioasis.Application.Reservations.Outcomes;

/// <summary>
/// What can happen when the gateway is asked to place a reservation (brief 023, part 3). Each refusal from
/// <see cref="PatronExpired"/> to <see cref="Refused"/> is one row of the table of rule 6.
/// </summary>
public enum PlaceReservationOutcome
{
    Placed = 1,
    PatronExpired,
    LimitReached,
    AlreadyReserved,
    PatronOwes,
    PatronBlocked,
    Refused,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
