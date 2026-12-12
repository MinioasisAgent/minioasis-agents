using Minioasis.Application.Memberships.Models;

namespace Minioasis.Application.Memberships.UseCases;

/// <summary>
/// The start of a renewal's term and when each patron type would take effect (brief 029, rules 6 and 8).
/// </summary>
internal sealed record RenewalTerm(StoredMembership Membership, DateOnly Today, DateOnly Start, bool Expired)
{
    public static RenewalTerm Of(StoredMembership membership, DateOnly today) =>
        new(
            membership,
            today,
            MembershipRules.RenewalStart(membership.ExpiryDate, today),
            MembershipRules.IsExpired(membership.ExpiryDate, today));

    /// <summary>
    /// Rule 8: an expired membership takes the chosen type today. Otherwise the current type keeps it unchanged; the
    /// booked type takes effect on the day it is booked from; and any other type is booked from the start of the term.
    /// </summary>
    public DateOnly? TypeChangesOn(string patronTypeId)
    {
        if (Expired)
        {
            return string.Equals(patronTypeId, Membership.CategoryCode, StringComparison.Ordinal) ? null : Today;
        }

        if (Membership.Booking is { } booking && string.Equals(patronTypeId, booking.PatronTypeId, StringComparison.Ordinal))
        {
            return booking.From;
        }

        return string.Equals(patronTypeId, Membership.CategoryCode, StringComparison.Ordinal) ? null : Start;
    }

    /// <summary>A booking is written only for an unexpired membership, a type that is not the current one, and when none is stored.</summary>
    public bool NeedsBooking(string patronTypeId) =>
        !Expired
        && Membership.Booking is null
        && !string.Equals(patronTypeId, Membership.CategoryCode, StringComparison.Ordinal);
}
