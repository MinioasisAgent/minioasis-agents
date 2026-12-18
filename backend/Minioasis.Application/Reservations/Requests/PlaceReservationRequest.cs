namespace Minioasis.Application.Reservations.Requests;

/// <summary>
/// The input to place a reservation: the patron id from the route and the title id from the body, as the client sent
/// them, not yet validated (brief 023, part 3). The title id is <c>null</c> when it is missing or null.
/// </summary>
public sealed record PlaceReservationRequest(string PatronId, string? TitleId);
