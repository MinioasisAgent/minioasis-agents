namespace Minioasis.Application.Reservations.Responses;

/// <summary>
/// A title's name and its current reservations, of every patron (brief 038, part 3, "Koha operations").
/// </summary>
/// <param name="Title">The title, or <c>null</c> when it has none.</param>
public sealed record TitleReservationsResponse(string? Title, IReadOnlyList<TitleReservationResponse> Reservations);
