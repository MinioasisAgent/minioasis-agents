namespace Minioasis.Application.Reservations.Responses;

/// <summary>
/// One page of the reserved titles with a copy on the shelf, oldest reservation first, and the number of all of them
/// (brief 023, part 2, step 11): the schema <c>ReservationsToFetchPage</c>. The page is empty when it lies past the end.
/// </summary>
public sealed record ReservationsToFetchResponse(int Total, IReadOnlyList<ReservationToFetchResponse> Titles);
