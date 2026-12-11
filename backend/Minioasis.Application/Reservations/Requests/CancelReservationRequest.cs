namespace Minioasis.Application.Reservations.Requests;

/// <summary>
/// The input to cancel a reservation: the patron id and the reservation id from the route, not yet validated (brief
/// 023, part 3).
/// </summary>
public sealed record CancelReservationRequest(string PatronId, string ReservationId);
