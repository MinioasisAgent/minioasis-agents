namespace Minioasis.Application.Memberships.Responses;

/// <summary>
/// One possible upgrade with every line of its calculation (brief 029, part 2, step 3, and rules 1 to 3). Each amount
/// is rounded to two decimal places, half away from zero, and <paramref name="Amount"/> is
/// <paramref name="NewTypeCost"/> minus <paramref name="Credit"/>.
/// </summary>
/// <param name="DaysLeft">The days from today to the expiration date, both included.</param>
/// <param name="CurrentFee">
/// The fee that the credit uses: the fee that the patron paid for the current type, or that type's fee today when the
/// fee paid is not known (rule 11).
/// </param>
/// <param name="CurrentDays">The length of the current type in days: 30 or 365.</param>
/// <param name="NewDays">The length of the new type in days: 30 or 365.</param>
/// <param name="NewTypeCost">
/// For the same length, the new fee for the days left; from 1 month to 1 year, the whole new fee.
/// </param>
/// <param name="ExpiryDate">The expiration date after the upgrade.</param>
/// <param name="ExpiryChanges">True from 1 month to 1 year, when a new year starts today.</param>
/// <param name="DepositDifference">The new type's deposit minus the deposit held (brief 060, rule 1).</param>
public sealed record UpgradeOptionResponse(
    string PatronTypeId,
    string PatronTypeName,
    int DaysLeft,
    decimal CurrentFee,
    int CurrentDays,
    decimal Credit,
    decimal NewFee,
    int NewDays,
    decimal NewTypeCost,
    decimal Amount,
    DateOnly ExpiryDate,
    bool ExpiryChanges,
    decimal DepositDifference);
