namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// The registration date and the expiration date of a membership. Both days count (brief 028, decision 1).
/// </summary>
public sealed record PatronMembership(DateOnly DateEnrolled, DateOnly ExpiryDate)
{
    /// <summary>
    /// The membership that starts on <paramref name="start"/> for a patron type of <paramref name="membershipMonths"/>:
    /// 30 days for 1 month and 365 days for 12 months, both ends included (brief 028, rule 1). Any other length,
    /// <c>null</c> included, is not usable, and the result is <c>null</c> (rules 2 and 5).
    /// </summary>
    public static PatronMembership? StartingOn(DateOnly start, int? membershipMonths) => membershipMonths switch
    {
        1 => new PatronMembership(start, start.AddDays(29)),
        12 => new PatronMembership(start, start.AddDays(364)),
        _ => null,
    };
}
