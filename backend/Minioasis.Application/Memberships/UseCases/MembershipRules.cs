using Minioasis.Application.Memberships.Responses;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.UseCases;
using System.Globalization;

namespace Minioasis.Application.Memberships.UseCases;

/// <summary>
/// The rules of brief 029, part 3, that the membership operations share: lengths, days left, what counts as an
/// upgrade, the calculation of an upgrade, and the start of a renewal.
/// </summary>
internal static class MembershipRules
{
    /// <summary>The length of a membership in days: 30 for 1 month and 365 for 12 months, otherwise <c>null</c> (brief 028, rule 1).</summary>
    public static int? LengthInDays(int? membershipMonths) => membershipMonths switch
    {
        1 => 30,
        12 => 365,
        _ => null,
    };

    /// <summary>An amount rounded to two decimal places, halves away from zero (decision 7).</summary>
    public static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);

    /// <summary>A membership has expired when its expiration date is before today.</summary>
    public static bool IsExpired(DateOnly expiryDate, DateOnly today) => expiryDate < today;

    /// <summary>The name that staff see for a patron type.</summary>
    public static string Name(PatronCategory type) => ListRules.NameOrCode(type.Name, type.Code);

    /// <summary>A day as staff see it in a message: DD/MM/YYYY.</summary>
    public static string Format(DateOnly day) => day.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    /// <summary>
    /// Rule 1: the candidate has the same length as the current type and a higher enrolment fee, or the current type is
    /// 1 month and the candidate 1 year. A type without a usable length is never an upgrade, nor upgraded.
    /// </summary>
    public static bool IsUpgrade(PatronCategory current, PatronCategory candidate) =>
        LengthInDays(current.MembershipMonths) is not null
        && LengthInDays(candidate.MembershipMonths) is not null
        && ((current.MembershipMonths == candidate.MembershipMonths && candidate.EnrolmentFee > current.EnrolmentFee)
            || (current.MembershipMonths == 1 && candidate.MembershipMonths == 12));

    /// <summary>
    /// Rules 2 and 3 for an upgrade from <paramref name="current"/> to <paramref name="candidate"/>, which must be an
    /// upgrade (<see cref="IsUpgrade"/>), of a membership that has not expired. Each line is rounded, and the amount is
    /// the difference of the rounded lines; it is below 0 when the credit is larger than the new fee.
    /// </summary>
    public static UpgradeOptionResponse Quote(
        PatronCategory current,
        PatronCategory candidate,
        DateOnly expiryDate,
        DateOnly today)
    {
        var currentDays = LengthInDays(current.MembershipMonths)
            ?? throw new ArgumentException("The current type has no usable length.", nameof(current));
        var newDays = LengthInDays(candidate.MembershipMonths)
            ?? throw new ArgumentException("The new type has no usable length.", nameof(candidate));
        var daysLeft = expiryDate.DayNumber - today.DayNumber + 1;
        var credit = Round(current.EnrolmentFee * daysLeft / currentDays);
        var sameLength = currentDays == newDays;
        var newTypeCost = sameLength ? Round(candidate.EnrolmentFee * daysLeft / newDays) : Round(candidate.EnrolmentFee);
        var newExpiry = sameLength
            ? expiryDate
            : PatronMembership.StartingOn(today, candidate.MembershipMonths)!.ExpiryDate;

        return new UpgradeOptionResponse(
            candidate.Code,
            Name(candidate),
            daysLeft,
            current.EnrolmentFee,
            currentDays,
            credit,
            candidate.EnrolmentFee,
            newDays,
            newTypeCost,
            newTypeCost - credit,
            newExpiry,
            ExpiryChanges: !sameLength,
            DepositDifference: candidate.DepositOrZero - current.DepositOrZero);
    }

    /// <summary>
    /// Brief 030, rule 9: the deposit to collect, above 0, or to hand back, below 0, when the patron renews with
    /// <paramref name="chosen"/>; a terminated patron pays the whole deposit again.
    /// </summary>
    public static decimal RenewalDepositDifference(PatronCategory current, PatronCategory chosen, bool terminated) =>
        terminated ? chosen.DepositOrZero : chosen.DepositOrZero - current.DepositOrZero;
}
