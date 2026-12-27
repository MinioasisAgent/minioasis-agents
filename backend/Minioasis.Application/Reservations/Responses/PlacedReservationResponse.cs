namespace Minioasis.Application.Reservations.Responses;

/// <summary>
/// A reservation just placed (brief 023, part 2, step 3): the schema <c>PlacedReservation</c>, which has the fields of
/// <see cref="PatronReservationResponse"/> and <paramref name="CopyOnShelf"/>.
/// </summary>
/// <param name="CopyOnShelf">
/// Whether the title had a copy on the shelf (rule 10) when it was read, before the write.
/// </param>
public sealed record PlacedReservationResponse(
    string Id,
    string? TitleId,
    string? Title,
    DateOnly ReservedOn,
    string State,
    int? QueuePosition,
    string? Barcode,
    DateOnly? LastDay,
    bool CopyOnShelf)
{
    public static PlacedReservationResponse From(PatronReservationResponse reservation, bool copyOnShelf) =>
        new(
            reservation.Id,
            reservation.TitleId,
            reservation.Title,
            reservation.ReservedOn,
            reservation.State,
            reservation.QueuePosition,
            reservation.Barcode,
            reservation.LastDay,
            copyOnShelf);
}
