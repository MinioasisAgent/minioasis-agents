using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Responses;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Notices.Models;

/// <summary>
/// One notice of brief 038, step 13 or 14: what happened, to which patron, and for which title. Each kind is one nested
/// record. A value that the action does not know is <c>null</c>, and the notice leaves it out. A card number is only for
/// the log (part 3, "Logging"). Amounts are rounded to two decimal places.
/// </summary>
public abstract record PatronNotice
{
    private PatronNotice()
    {
    }

    /// <summary>Staff checked a book out to the patron.</summary>
    public sealed record CheckedOut(PatronId PatronId, string? CardNumber, string? Title, DateOnly DueDate) : PatronNotice;

    /// <summary>Staff checked in a book that the patron had.</summary>
    public sealed record CheckedIn(PatronId PatronId, string? CardNumber, string? Title) : PatronNotice;

    /// <summary>
    /// A copy was set aside for the patron's reservation. A last day of <c>null</c> is read from the title's reservations
    /// after the action, as is a title of <c>null</c> (part 3, "Koha operations").
    /// </summary>
    public sealed record ReadyForCollection(PatronId PatronId, string? CardNumber, TitleId TitleId, string? Title, DateOnly? LastDay) : PatronNotice;

    /// <summary>Staff cancelled the patron's reservation.</summary>
    public sealed record ReservationCancelled(PatronId PatronId, string? Title) : PatronNotice;

    /// <summary>
    /// Staff placed a reservation for the patron. <paramref name="QueuePosition"/> is the patron's place when the
    /// reservation waits in the queue, and otherwise <c>null</c>.
    /// </summary>
    public sealed record ReservationPlaced(PatronId PatronId, string? CardNumber, string? Title, int? QueuePosition) : PatronNotice;

    /// <summary>
    /// "Check out anyway" took a book that was ready for another patron, whose reservation is back as number 1 in the
    /// queue (brief 045, rule 3). The patron is read from the title's reservations after the action.
    /// </summary>
    public sealed record NoLongerReady(ReservationId ReservationId, TitleId TitleId, string? Title) : PatronNotice;

    /// <summary>
    /// The action changed the places in the title's queue (rule 7). Every reservation that waits in the queue after the
    /// action, at a place from <paramref name="FromPlace"/> to <paramref name="ToPlace"/>, has a new place. A
    /// <paramref name="ToPlace"/> of <c>null</c> sets no end. A <paramref name="FromPlace"/> of <c>null</c> stands for a
    /// check-in, whose answer does not say which place Koha filled: see <see cref="Moved"/>.
    /// </summary>
    public sealed record QueueMoved(TitleId TitleId, string? Title, int? FromPlace, int? ToPlace) : PatronNotice
    {
        /// <summary>
        /// The reservations of <paramref name="reservations"/>, which are the title's reservations after the action,
        /// whose place in the queue the action changed, in the order of their places. When the place that Koha filled
        /// is not known, it is the place of the first reservation in the queue that is not suspended: Koha fills the
        /// first reservation that it can, and passes over a suspended one, which keeps its place.
        /// </summary>
        public IReadOnlyList<TitleReservationResponse> Moved(IReadOnlyList<TitleReservationResponse> reservations)
        {
            var queued = reservations
                .Where(reservation => reservation is { State: ReservationStates.Queued, QueuePosition: not null })
                .OrderBy(reservation => reservation.QueuePosition)
                .ToList();
            var from = FromPlace ?? queued.FirstOrDefault(reservation => !reservation.Suspended)?.QueuePosition;
            return from is null
                ? []
                : [.. queued.Where(reservation => reservation.QueuePosition >= from && (ToPlace is null || reservation.QueuePosition <= ToPlace))];
        }
    }

    /// <summary>Staff recorded a payment of the patron's fines (brief 022).</summary>
    public sealed record FinesPaid(PatronId PatronId, string? CardNumber, decimal Amount) : PatronNotice;

    /// <summary>
    /// Staff waived one charge (brief 022). <paramref name="ChargeKind"/> is the kind of the charge, as the API names it,
    /// such as <c>overdue</c>.
    /// </summary>
    public sealed record ChargeWaived(PatronId PatronId, string? CardNumber, string ChargeKind, decimal Amount) : PatronNotice;

    /// <summary>
    /// Staff renewed the patron's membership (brief 029). <paramref name="RejoiningDeposit"/> is the deposit that a
    /// terminated patron paid to rejoin (brief 060, rule 10), and <c>null</c> for any other renewal.
    /// </summary>
    public sealed record MembershipRenewed(PatronId PatronId, decimal Fee, DateOnly ExpiryDate, decimal? RejoiningDeposit) : PatronNotice;

    /// <summary>Staff upgraded the patron's membership to the patron type with the name <paramref name="PatronType"/> (brief 029).</summary>
    public sealed record MembershipUpgraded(PatronId PatronId, string PatronType, decimal Fee, DateOnly ExpiryDate) : PatronNotice;

    /// <summary>
    /// Staff terminated the patron (brief 030). <paramref name="Deposit"/> is the deposit held before the termination
    /// (brief 060, rule 10). <paramref name="Donated"/> is the amount donated, for "deposit donated" only.
    /// </summary>
    public sealed record MembershipEnded(
        PatronId PatronId,
        string? CardNumber,
        TerminationReason Reason,
        decimal Deposit,
        decimal Owed,
        decimal? Donated) : PatronNotice;
}
