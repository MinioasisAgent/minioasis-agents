using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Responses;
using System.Globalization;

namespace Minioasis.Application.Reservations.UseCases;

/// <summary>
/// The rules of brief 023, part 3, that the reservation operations apply to what the library system holds.
/// </summary>
internal static class ReservationRules
{
    /// <summary>Koha's status of a reservation whose book is ready for pickup.</summary>
    private const string Waiting = "W";

    public static IReadOnlyDictionary<string, string> NoMetadata { get; } = new Dictionary<string, string>();

    /// <summary>
    /// The reservation as the client sees it (rule 8). It is queued, with its priority as its place, when it has no
    /// status; ready for pickup, with the copy's barcode and its last day, when the status is <c>W</c>; and being set
    /// aside for any other status. <paramref name="title"/> replaces the reservation's own title when given.
    /// </summary>
    public static PatronReservationResponse ToResponse(StoredReservation reservation, string? title = null)
    {
        ArgumentNullException.ThrowIfNull(reservation);

        var titleId = reservation.TitleId?.ToString(CultureInfo.InvariantCulture);
        var shownTitle = title ?? reservation.Title;
        return reservation.Status switch
        {
            null => new PatronReservationResponse(
                reservation.Id.ToString(), titleId, shownTitle, reservation.ReservedOn, ReservationStates.Queued, reservation.Priority, null, null),
            Waiting => new PatronReservationResponse(
                reservation.Id.ToString(), titleId, shownTitle, reservation.ReservedOn, ReservationStates.ReadyForPickup, null, reservation.Barcode, reservation.LastDay),
            _ => new PatronReservationResponse(
                reservation.Id.ToString(), titleId, shownTitle, reservation.ReservedOn, ReservationStates.SettingAside, null, null, null),
        };
    }

    /// <summary>Oldest first: by the day it was placed, then by its number, which Koha gives in order (part 2, step 1).</summary>
    public static IEnumerable<StoredReservation> Ordered(IEnumerable<StoredReservation> reservations) =>
        reservations.OrderBy(reservation => reservation.ReservedOn).ThenBy(reservation => reservation.Id.Value);

    /// <summary>Whether the reservation still waits in the queue, which is when the library system gives it no status (rule 7).</summary>
    public static bool IsQueued(StoredReservation reservation) => reservation.Status is null;

    /// <summary>A copy can be lent when it is not lost, not withdrawn, and not marked "not for loan" (rule 3).</summary>
    public static bool CanBeLent(TitleCopy copy) => copy.LostStatus == 0 && copy.Withdrawn == 0 && copy.NotForLoanStatus == 0;

    /// <summary>
    /// A copy is on the shelf when it can be lent, is not checked out, and no current reservation of the title names
    /// it (rule 4).
    /// </summary>
    public static bool IsOnShelf(TitleCopy copy, IEnumerable<StoredReservation> titleReservations) =>
        CanBeLent(copy)
        && !copy.CheckedOut
        && !titleReservations.Any(reservation => reservation.ItemId == copy.ItemId.Value);

    public static ReadyReservationResponse ToResponse(ReadyReservation reservation)
    {
        ArgumentNullException.ThrowIfNull(reservation);

        return new ReadyReservationResponse(
            reservation.Id.ToString(),
            reservation.TitleId?.ToString(CultureInfo.InvariantCulture),
            reservation.Title,
            reservation.Barcode,
            reservation.Patron is null ? null : ToResponse(reservation.Patron),
            reservation.ReadySince,
            reservation.LastDay);
    }

    public static IReadOnlyDictionary<string, string> PatronMetadata(PatronId patronId) =>
        new Dictionary<string, string> { ["id"] = patronId.ToString() };

    /// <summary>
    /// The name is the first name, a space, and the last name; a part that the library system does not hold is left
    /// out, as for a patron in a return (brief 008, part 3, rule 5).
    /// </summary>
    private static ReadyPatronResponse ToResponse(ReadyPatron patron) =>
        new(
            patron.Id.ToString(),
            patron.CardNumber,
            string.Join(' ', new[] { patron.FirstName, patron.LastName }.Where(part => !string.IsNullOrWhiteSpace(part))),
            patron.Mobile);
}
