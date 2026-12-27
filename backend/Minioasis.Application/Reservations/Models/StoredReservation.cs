using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Reservations.Models;

/// <summary>
/// One current reservation as the library system holds it (brief 023, part 3).
/// </summary>
/// <param name="PatronId">The patron who placed it.</param>
/// <param name="TitleId">The number of the title, or <c>null</c> when the library system no longer holds the title.</param>
/// <param name="Title">The title, or <c>null</c> when the read did not include it or the title has none.</param>
/// <param name="ReservedOn">The day on which it was placed.</param>
/// <param name="Status">
/// The library system's state: <c>null</c> while it waits in the queue, <c>W</c> when the book is ready for pickup, and
/// another value while the book is being set aside.
/// </param>
/// <param name="Priority">The place in the queue while the reservation waits in it.</param>
/// <param name="ItemId">The number of the copy that the reservation names, or <c>null</c> when it names none.</param>
/// <param name="Barcode">The barcode of that copy, or <c>null</c> when the read did not include it or it has none.</param>
/// <param name="LastDay">The last day on which the patron can collect the book, or <c>null</c>.</param>
/// <param name="Suspended">Whether the reservation is suspended, so that the library system does not fill it now.</param>
public sealed record StoredReservation(
    ReservationId Id,
    PatronId PatronId,
    int? TitleId,
    string? Title,
    DateOnly ReservedOn,
    string? Status,
    int Priority,
    int? ItemId,
    string? Barcode,
    DateOnly? LastDay,
    bool Suspended);
