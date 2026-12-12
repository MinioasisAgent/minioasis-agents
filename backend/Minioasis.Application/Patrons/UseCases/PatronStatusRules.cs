using Minioasis.Application.Patrons.Models;
using System.Globalization;

namespace Minioasis.Application.Patrons.UseCases;

/// <summary>
/// The status of a patron (brief 030, rule 2): terminated with the attribute <c>TERMINATED</c>; otherwise suspended
/// when the membership has expired or the balance is above 0 and at least the deposit; otherwise active.
/// </summary>
internal static class PatronStatusRules
{
    /// <param name="termination">The patron's termination, or <c>null</c>.</param>
    /// <param name="expired">Whether the expiration date is before today, as the library system reports it (brief 028).</param>
    /// <param name="balance">The patron's balance in the library system, not rounded.</param>
    /// <param name="deposit">The deposit of the patron's type, 0 when the library system holds none.</param>
    public static PatronStatus Of(PatronTermination? termination, bool expired, decimal balance, int deposit)
    {
        var owed = balance > 0m ? Math.Round(balance, 2, MidpointRounding.AwayFromZero) : 0m;
        if (termination is not null)
        {
            return new PatronStatus(PatronState.Terminated, null, owed, deposit, termination.On, termination.Reason);
        }

        var owes = owed > 0m && owed >= deposit;
        SuspensionReason? reason = expired ? SuspensionReason.Expired : owes ? SuspensionReason.Owes : null;
        return new PatronStatus(
            reason is null ? PatronState.Active : PatronState.Suspended,
            reason,
            owed,
            deposit,
            TerminatedOn: null,
            TerminationReason: null);
    }

    /// <summary>The values of the placeholders of <c>patrons.owes_deposit</c>: both amounts with two decimal places.</summary>
    public static IReadOnlyDictionary<string, string> OwesDepositMetadata(PatronStatus status) =>
        new Dictionary<string, string>
        {
            ["owed"] = status.Owed.ToString("0.00", CultureInfo.InvariantCulture),
            ["deposit"] = status.Deposit.ToString("0.00", CultureInfo.InvariantCulture),
        };
}
