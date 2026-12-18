namespace Minioasis.Api.Reservations.Requests;

/// <summary>The body of <c>placeReservation</c> (brief 023, part 3). Application checks the title id (CD-002).</summary>
internal sealed record PlaceReservationRequestBody(string? TitleId);
