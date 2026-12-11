namespace Minioasis.Application.Reservations.Responses;

/// <summary>
/// One current reservation of a patron (brief 023, part 3, rule 8): the schema <c>PatronReservation</c>. The
/// identifiers are decimal strings, and <paramref name="State"/> is one of <see cref="ReservationStates"/>.
/// </summary>
/// <param name="QueuePosition">The place in the queue when the state is queued; otherwise <c>null</c>.</param>
/// <param name="Barcode">The barcode of the set-aside copy when the state is ready for pickup; otherwise <c>null</c>.</param>
/// <param name="LastDay">The last day to collect the book when the state is ready for pickup; otherwise <c>null</c>.</param>
public sealed record PatronReservationResponse(
    string Id,
    string? TitleId,
    string? Title,
    DateOnly ReservedOn,
    string State,
    int? QueuePosition,
    string? Barcode,
    DateOnly? LastDay);
