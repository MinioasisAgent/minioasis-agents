using Minioasis.Application.Deposits.Errors;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Deposits.Models;

/// <summary>
/// One patron's deposit as the entries of the patron's account give it (brief 060, rules 1 and 6).
/// </summary>
/// <param name="Held">The deposit held (rule 1), rounded to two decimal places.</param>
/// <param name="Unpaid">What the patron still owes of the <c>DEPOSIT</c> charges, rounded to two decimal places.</param>
/// <param name="Unsettled">
/// Each <c>DEPOSIT_OUT</c>, <c>DONATION</c>, or <c>DEPOSIT_KEPT</c> charge that waits for its <c>FROM_DEPOSIT</c>
/// credit.
/// </param>
internal sealed record PatronDeposit(decimal Held, decimal Unpaid, IReadOnlyList<AccountCharge> Unsettled)
{
    /// <summary>
    /// Rule 6: a deposit movement stopped half-way, because a charge waits for its credit, or because a terminated
    /// patron still has a deposit held.
    /// </summary>
    public bool IsUnfinished(bool terminated) => Unsettled.Count > 0 || (terminated && Held > 0m);

    /// <summary>
    /// The refusal of an action that a terminated patron cannot have, in the order of part 3:
    /// <c>deposits.unfinished</c>, <c>patrons.terminated</c>, and <c>deposits.unpaid</c>; or <c>null</c> when none
    /// applies.
    /// </summary>
    public ApplicationErrorDefinition? Refusal(bool terminated) =>
        IsUnfinished(terminated) ? DepositErrorDefinitions.Unfinished
        : terminated ? PatronErrorDefinitions.Terminated
        : Unpaid > 0m ? DepositErrorDefinitions.Unpaid
        : null;
}
