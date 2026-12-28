namespace Minioasis.Application.Reservations.Requests;

/// <summary>
/// The input to place a reservation: the patron id from the route and the title id from the body, as the client sent
/// them, not yet validated (brief 023, part 3). The title id is <c>null</c> when it is missing or null.
/// <paramref name="PlacedByPatron"/> is true when the patron places the reservation in the Telegram bot, which then
/// sends no notice of it (brief 038, step 13).
/// </summary>
public sealed record PlaceReservationRequest(string PatronId, string? TitleId, bool PlacedByPatron = false);
