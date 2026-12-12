namespace Minioasis.Application.Reservations.Responses;

/// <summary>
/// One page of the books ready for pickup, earliest last day first, in Koha's order, and the number of all of them
/// (brief 023, part 2, step 7). The page is empty when it lies past the end.
/// </summary>
public sealed record ReadyReservationsResponse(int Total, IReadOnlyList<ReadyReservationResponse> Reservations);
