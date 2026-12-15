using Minioasis.Application.Patrons.Models;
using System.Globalization;

namespace Minioasis.Application.Patrons.UseCases;

/// <summary>
/// The status of a patron (brief 036, rule 2): terminated with the attribute <c>TERMINATED</c>; otherwise suspended
/// when the membership has expired, when the balance is above 0 and at least the deposit, or when the balance and the
/// fine so far of the late books together are above 0 and at least the deposit, in this order; otherwise active.
/// </summary>
internal static class PatronStatusRules
{
    /// <param name="termination">The patron's termination, or <c>null</c>.</param>
    /// <param name="expired">Whether the expiration date is before today, as the library system reports it (brief 028).</param>
    /// <param name="balance">The patron's balance in the library system, not rounded.</param>
    /// <param name="deposit">The deposit of the patron's type, 0 when the library system holds none.</param>
    /// <param name="lateFinesSoFar">The fine so far of the patron's late books (brief 036, rule 1), 0 or more.</param>
    public static PatronStatus Of(PatronTermination? termination, bool expired, decimal balance, int deposit, decimal lateFinesSoFar)
    {
        var owed = balance > 0m ? Round(balance) : 0m;
        var late = Round(lateFinesSoFar);
        if (termination is not null)
        {
            return new PatronStatus(PatronState.Terminated, null, owed, deposit, late, termination.On, termination.Reason);
        }

        SuspensionReason? reason = expired ? SuspensionReason.Expired
            : Reaches(owed, deposit) ? SuspensionReason.Owes
            : Reaches(owed + late, deposit) ? SuspensionReason.LateBooks
            : null;
        return new PatronStatus(
            reason is null ? PatronState.Active : PatronState.Suspended,
            reason,
            owed,
            deposit,
            late,
            TerminatedOn: null,
            TerminationReason: null);
    }

    /// <summary>The values of the placeholders of <c>patrons.owes_deposit</c>: both amounts with two decimal places.</summary>
    public static IReadOnlyDictionary<string, string> OwesDepositMetadata(PatronStatus status) =>
        new Dictionary<string, string>
        {
            ["owed"] = Format(status.Owed),
            ["deposit"] = Format(status.Deposit),
        };

    /// <summary>
    /// The values of the placeholders of <c>patrons.late_books_reach_deposit</c> (brief 036, step 4): the three amounts
    /// with two decimal places.
    /// </summary>
    public static IReadOnlyDictionary<string, string> LateBooksMetadata(PatronStatus status) =>
        new Dictionary<string, string>
        {
            ["owed"] = Format(status.Owed),
            ["late"] = Format(status.LateFinesSoFar),
            ["deposit"] = Format(status.Deposit),
        };

    private static bool Reaches(decimal amount, int deposit) => amount > 0m && amount >= deposit;

    private static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);

    private static string Format(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);
}
