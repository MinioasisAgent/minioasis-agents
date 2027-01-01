using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Deposits.UseCases;

/// <summary>
/// Moves money out of a patron's deposit (brief 060, rules 3 and 5). Every movement is a charge and then a
/// <c>FROM_DEPOSIT</c> credit that names it, because a charge that waits for its credit can be found and finished
/// (decision 3). Each write is sent one time. A failure of Koha is thrown as
/// <see cref="Shared.Errors.KohaFailedException"/>, and no further write is made after it.
/// </summary>
public sealed class DepositWithdrawal(IPatronAccountGateway accounts)
{
    /// <summary>Rule 3: hands <paramref name="amount"/> of the deposit back to the patron.</summary>
    internal async Task HandBackAsync(PatronId patronId, decimal amount, CancellationToken cancellationToken)
    {
        var handedBack = await accounts.AddChargeAsync(patronId, DebitTypes.DepositOut, amount, note: null, cancellationToken);
        await accounts.TakeFromDepositAsync(patronId, amount, [handedBack], cancellationToken);
    }

    /// <summary>
    /// Rule 5: moves the whole deposit held, <paramref name="held"/>, above 0, of a patron whose termination is stored.
    /// It adds only what <paramref name="owed"/>, the patron's owed charges, does not hold yet, so that it also finishes
    /// a termination that stopped half-way (rule 7). It never records a payment.
    /// </summary>
    /// <remarks>
    /// The charges that the credit names owe at least the deposit held, because Koha would set the rest of a credit
    /// against another owed charge, or keep it as unapplied credit. So a charge that waits but is smaller than what is to
    /// be moved, such as an earlier hand-back that Koha recorded late, gets a second charge for the difference. An owed
    /// <c>DEPOSIT</c> charge is never named: staff pay it or correct it (brief 061, rule 1).
    /// </remarks>
    internal async Task CloseAsync(
        PatronId patronId,
        PatronTermination termination,
        decimal held,
        IReadOnlyList<OwedCharge> owed,
        CancellationToken cancellationToken)
    {
        if (termination.Reason == TerminationReason.RulesBroken)
        {
            // The credit names only these charges, so that the fines stay owed.
            List<OwedCharge> waiting = [.. owed.Where(charge => charge.DebitType == DebitTypes.DepositKept)];
            List<int> kept = [.. waiting.Select(charge => charge.Id)];
            await AddMissingAsync(DebitTypes.DepositKept, held, waiting, termination.Explanation, kept);
            await accounts.TakeFromDepositAsync(patronId, held, kept, cancellationToken);
            return;
        }

        // The fines come first. A fine that Koha gained after the termination lowers the donation and the amount handed
        // back, because the entries can never take out more than the deposit held.
        List<OwedCharge> settled = [.. owed.Where(charge => charge.DebitType != DebitTypes.Deposit)];
        var fines = FinesRules.Round(settled.Where(charge => !FinesRules.LeavesDeposit(charge.DebitType)).Sum(charge => charge.Owed));
        var left = Math.Max(held - fines, 0m);
        var donated = Math.Min(termination.Donated ?? 0m, left);

        List<int> named = [.. settled.Select(charge => charge.Id)];
        await AddMissingAsync(DebitTypes.Donation, donated, settled, note: null, named);
        await AddMissingAsync(DebitTypes.DepositOut, left - donated, settled, note: null, named);
        await accounts.TakeFromDepositAsync(patronId, held, named, cancellationToken);

        async Task AddMissingAsync(string debitType, decimal amount, List<OwedCharge> waiting, string? note, List<int> charges)
        {
            var missing = FinesRules.Round(amount - waiting.Where(charge => charge.DebitType == debitType).Sum(charge => charge.Owed));
            if (missing > 0m)
            {
                charges.Add(await accounts.AddChargeAsync(patronId, debitType, missing, note, cancellationToken));
            }
        }
    }
}
