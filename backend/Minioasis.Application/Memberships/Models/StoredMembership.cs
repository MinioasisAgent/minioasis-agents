namespace Minioasis.Application.Memberships.Models;

/// <summary>
/// What an upgrade or a renewal needs to know about a patron's membership before it writes (brief 029, part 3), as the
/// library system holds it.
/// </summary>
/// <param name="Surname">
/// The patron's surname, which a change of the membership sends back unchanged because the library system requires it.
/// </param>
/// <param name="LibraryCode">
/// The code of the patron's library, which a change of the membership sends back unchanged for the same reason.
/// </param>
/// <param name="CategoryCode">The code of the patron's category: the current patron type.</param>
/// <param name="ExpiryDate">The expiration date of the membership.</param>
/// <param name="Booking">The patron type booked at a renewal (rule 8), or <c>null</c>.</param>
/// <param name="TerminationId">
/// The library system's number of the stored attribute <c>TERMINATED</c> of a terminated patron, which rejoining deletes
/// (brief 030, rule 8), or <c>null</c> when the patron is not terminated.
/// </param>
/// <param name="PaidFee">The stored fee that the patron paid (brief 029, rule 11), or <c>null</c> when none is stored.</param>
public sealed record StoredMembership(
    string? Surname,
    string LibraryCode,
    string CategoryCode,
    DateOnly ExpiryDate,
    StoredBooking? Booking,
    int? TerminationId = null,
    StoredPaidFee? PaidFee = null)
{
    public bool IsTerminated => TerminationId is not null;
}
