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

    /// <summary>
    /// A copy can be lent when it is not lost, not withdrawn, and not marked "not for loan", itself or through its item
    /// type (rule 3).
    /// </summary>
    public static bool CanBeLent(TitleCopy copy) => copy.LostStatus == 0 && copy.Withdrawn == 0 && copy.NotForLoanStatus == 0;

    /// <summary>
    /// A copy is on the shelf when it can be lent, is not checked out, and none of <paramref name="reservations"/> names
    /// it (rule 10). <paramref name="reservations"/> must hold every current reservation of the copy's title.
    /// </summary>
    public static bool IsOnShelf(TitleCopy copy, IEnumerable<StoredReservation> reservations) =>
        IsOnShelf(copy, reservations.Any(reservation => reservation.ItemId == copy.ItemId.Value));

    /// <summary>
    /// The same rule, for a caller that already knows whether a current reservation names the copy, which
    /// <paramref name="named"/> says.
    /// </summary>
    public static bool IsOnShelf(TitleCopy copy, bool named) => CanBeLent(copy) && !copy.CheckedOut && !named;

    /// <summary>A reservation waits in the queue when it has no status and is not suspended (rules 10 and 11).</summary>
    public static bool IsQueued(StoredReservation reservation) => reservation.Status is null && !reservation.Suspended;

    public static ReadyReservationResponse ToResponse(ReadyReservation reservation)
    {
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
