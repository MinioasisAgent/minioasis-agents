using Minioasis.Application.Memberships.Models;

namespace Minioasis.Application.Memberships.UseCases;

/// <summary>
/// The start of a renewal's term and when each patron type would take effect (brief 029, rules 6 and 8; brief 030,
/// rule 8).
/// </summary>
/// <param name="Restarts">
/// True when the membership has expired or the patron is terminated: the new term starts today, and the chosen type
/// takes effect at once.
/// </param>
internal sealed record RenewalTerm(StoredMembership Membership, DateOnly Today, DateOnly Start, bool Restarts)
{
    /// <summary>Rule 6: a renewal starts on the day after the expiration date, or today when the membership restarts.</summary>
    public static RenewalTerm Of(StoredMembership membership, DateOnly today)
    {
        var restarts = MembershipRules.IsExpired(membership.ExpiryDate, today) || membership.IsTerminated;
        return new(membership, today, restarts ? today : membership.ExpiryDate.AddDays(1), restarts);
    }

    /// <summary>
    /// Rule 8: a membership that restarts takes the chosen type today. Otherwise the current type keeps it unchanged;
    /// the booked type takes effect on the day it is booked from; and any other type is booked from the start of the
    /// term.
    /// </summary>
    public DateOnly? TypeChangesOn(string patronTypeId)
    {
        if (Restarts)
        {
            return string.Equals(patronTypeId, Membership.CategoryCode, StringComparison.Ordinal) ? null : Today;
        }

        if (Membership.Booking is { } booking && string.Equals(patronTypeId, booking.PatronTypeId, StringComparison.Ordinal))
        {
            return booking.From;
        }

        return string.Equals(patronTypeId, Membership.CategoryCode, StringComparison.Ordinal) ? null : Start;
    }

    /// <summary>A booking is written only for a membership that does not restart, a type that is not the current one, and when none is stored.</summary>
    public bool NeedsBooking(string patronTypeId) =>
        !Restarts
        && Membership.Booking is null
        && !string.Equals(patronTypeId, Membership.CategoryCode, StringComparison.Ordinal);
}
