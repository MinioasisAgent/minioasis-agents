using Minioasis.Application.Deposits.Models;
using Minioasis.Application.Fines.Models;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// What can be corrected, and how (brief 061, rules 1, 3, and 4). The two tables of the Fines tab and the two
/// corrections use the same rules, so that "Correct" is shown exactly where it is accepted.
/// </summary>
internal static class CorrectionRules
{
    /// <summary>
    /// Rule 1: whether the charge can be corrected, whatever the patron's other entries are. <paramref name="charge"/>
    /// and <paramref name="deposit"/> are of the same patron.
    /// </summary>
    public static bool IsCorrectable(AccountCharge charge, PatronDeposit deposit, bool terminated)
    {
        if (deposit.IsCorrected(charge.Id))
        {
            return false;
        }

        var owed = FinesRules.Round(charge.Owed);
        var whollyOwed = owed > 0m && owed == FinesRules.Round(charge.Amount);
        return charge.DebitType == DebitTypes.Deposit
            ? whollyOwed && CorrectionNote.EntryOf(charge.Note) is null
            : FinesRules.LeavesDeposit(charge.DebitType) && (whollyOwed || (owed == 0m && !terminated));
    }

    /// <summary>
    /// Rule 1: how much of the credit can still be corrected, rounded to two decimal places: what is left of a payment,
    /// a waiver without a correction as a whole, and 0 for every other credit.
    /// </summary>
    public static decimal Correctable(AccountCredit credit, PatronDeposit deposit) => credit.CreditType switch
    {
        CreditTypes.Payment => Math.Max(FinesRules.Round(credit.Amount - deposit.CorrectedAmount(credit.Id)), 0m),
        CreditTypes.Waiver when !deposit.IsCorrected(credit.Id) => FinesRules.Round(credit.Amount),
        _ => 0m,
    };

    /// <summary>
    /// The credit type that reverses a charge of the type <paramref name="debitType"/>, or <c>null</c> when none does.
    /// </summary>
    public static string? ReversalOf(string? debitType) => debitType switch
    {
        DebitTypes.DepositOut => CreditTypes.HandBackReversed,
        DebitTypes.Donation => CreditTypes.DonationReversed,
        DebitTypes.DepositKept => CreditTypes.KeptReversed,
        _ => null,
    };
}
