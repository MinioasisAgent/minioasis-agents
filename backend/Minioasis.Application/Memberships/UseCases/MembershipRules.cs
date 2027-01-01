using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Memberships.Responses;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.UseCases;
using System.Globalization;

namespace Minioasis.Application.Memberships.UseCases;

/// <summary>
/// The rules of brief 029, part 3, that the membership operations share: lengths, days left, what counts as an
/// upgrade, the fee paid, the calculation of an upgrade, and the start of a renewal.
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
    /// Rule 11: what a patron who pays for <paramref name="type"/> today has paid, which is its enrolment fee today.
    /// </summary>
    public static PaidFee PaidToday(PatronCategory type) => new(type.Code, Round(type.EnrolmentFee));

    /// <summary>
    /// Rule 11: the fee that the credit of an upgrade uses. It is the stored fee when that was paid for the patron's
    /// current type. Otherwise, and when no fee is stored or it cannot be read, it is the current type's fee today.
    /// </summary>
    public static decimal FeePaid(StoredMembership membership, PatronCategory current) =>
        membership.PaidFee?.Value is { } paid && string.Equals(paid.PatronTypeId, current.Code, StringComparison.Ordinal)
            ? paid.Fee
            : current.EnrolmentFee;

    /// <summary>
    /// Rules 2 and 3 for an upgrade of <paramref name="membership"/>, which has not expired, from its type
    /// <paramref name="current"/> to <paramref name="candidate"/>, which must be an upgrade (<see cref="IsUpgrade"/>).
    /// The credit uses the fee paid (<see cref="FeePaid"/>). Each line is rounded, and the amount is the difference of
    /// the rounded lines; it is below 0 when the credit is larger than the cost of the new type. The deposit difference
    /// is the candidate's deposit minus <paramref name="depositHeld"/> (brief 060, decision 4).
    /// </summary>
    public static UpgradeOptionResponse Quote(
        StoredMembership membership,
        PatronCategory current,
        PatronCategory candidate,
        decimal depositHeld,
        DateOnly today)
    {
        var expiryDate = membership.ExpiryDate;
        var feePaid = FeePaid(membership, current);
        var currentDays = LengthInDays(current.MembershipMonths)
            ?? throw new ArgumentException("The current type has no usable length.", nameof(current));
        var newDays = LengthInDays(candidate.MembershipMonths)
            ?? throw new ArgumentException("The new type has no usable length.", nameof(candidate));
        var daysLeft = expiryDate.DayNumber - today.DayNumber + 1;
        var credit = Round(feePaid * daysLeft / currentDays);
        var sameLength = currentDays == newDays;
        var newTypeCost = sameLength ? Round(candidate.EnrolmentFee * daysLeft / newDays) : Round(candidate.EnrolmentFee);
        var newExpiry = sameLength
            ? expiryDate
            : PatronMembership.StartingOn(today, candidate.MembershipMonths)!.ExpiryDate;

        return new UpgradeOptionResponse(
            candidate.Code,
            Name(candidate),
            daysLeft,
            feePaid,
            currentDays,
            credit,
            candidate.EnrolmentFee,
            newDays,
            newTypeCost,
            newTypeCost - credit,
            newExpiry,
            ExpiryChanges: !sameLength,
            DepositDifference: candidate.DepositOrZero - depositHeld);
    }

    /// <summary>
    /// The calculation of an upgrade as the note of its charge, such as "185 days left: 76.03 − 50.68" (brief 060, rule
    /// 4).
    /// </summary>
    public static string Note(UpgradeOptionResponse quote) =>
        string.Create(CultureInfo.InvariantCulture, $"{quote.DaysLeft} days left: {quote.NewTypeCost:0.00} \u2212 {quote.Credit:0.00}");
}
