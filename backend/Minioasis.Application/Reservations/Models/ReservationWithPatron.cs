using Minioasis.Application.Returns.Models;

namespace Minioasis.Application.Reservations.Models;

/// <summary>
/// A current reservation with its patron (brief 023, part 3, rule 10).
/// </summary>
/// <param name="Patron">The patron, or <c>null</c> when the library system no longer holds the patron.</param>
public sealed record ReservationWithPatron(StoredReservation Reservation, ReturnPatron? Patron);
