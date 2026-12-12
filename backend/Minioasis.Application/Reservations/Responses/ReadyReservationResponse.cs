namespace Minioasis.Application.Reservations.Responses;

/// <summary>
/// A book ready for pickup (brief 023, part 2, step 7): the schema <c>ReadyReservation</c>.
/// </summary>
public sealed record ReadyReservationResponse(
    string Id,
    string? TitleId,
    string? Title,
    string? Barcode,
    ReadyPatronResponse? Patron,
    DateOnly? ReadySince,
    DateOnly? LastDay);
