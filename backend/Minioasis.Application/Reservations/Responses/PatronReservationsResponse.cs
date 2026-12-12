namespace Minioasis.Application.Reservations.Responses;

/// <summary>
/// A patron's current reservations, oldest first (brief 023, part 2, step 1).
/// </summary>
public sealed record PatronReservationsResponse(IReadOnlyList<PatronReservationResponse> Reservations);
