namespace Minioasis.Application.Reservations.Models;

/// <summary>
/// A book that the library system has set aside and that its patron has not collected (brief 023, part 2, step 7).
/// </summary>
/// <param name="TitleId">The number of the title, or <c>null</c> when the library system no longer holds it.</param>
/// <param name="Title">The title, or <c>null</c>.</param>
/// <param name="Barcode">The barcode of the set-aside copy, or <c>null</c>.</param>
/// <param name="Patron">The patron, or <c>null</c> when the library system no longer holds the patron.</param>
/// <param name="ReadySince">The day on which the book was set aside, or <c>null</c>.</param>
/// <param name="LastDay">The last day on which the patron can collect the book, or <c>null</c>.</param>
public sealed record ReadyReservation(
    ReservationId Id,
    int? TitleId,
    string? Title,
    string? Barcode,
    ReadyPatron? Patron,
    DateOnly? ReadySince,
    DateOnly? LastDay);
