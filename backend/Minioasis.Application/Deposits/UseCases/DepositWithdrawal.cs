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
    /// Rule 5: moves the whole deposit held, <paramref name="held"/>, of a patron whose termination is stored. It adds
    /// only the charges that <paramref name="owed"/>, the patron's owed charges, does not hold yet, so that it also
    /// finishes a termination that stopped half-way (rule 7). It never records a payment.
    /// </summary>
    internal async Task CloseAsync(
        PatronId patronId,
        PatronTermination termination,
        decimal held,
        IReadOnlyList<OwedCharge> owed,
        CancellationToken cancellationToken)
    {
        if (termination.Reason == TerminationReason.RulesBroken)
        {
            // The credit names only this charge, so that the fines stay owed.
            var kept = owed.FirstOrDefault(charge => charge.DebitType == DebitTypes.DepositKept)?.Id
                ?? await accounts.AddChargeAsync(patronId, DebitTypes.DepositKept, held, termination.Explanation, cancellationToken);
            await accounts.TakeFromDepositAsync(patronId, held, [kept], cancellationToken);
            return;
        }

        // The fines come first. A fine that Koha gained after the termination lowers the donation and the amount handed
        // back, because the entries can never take out more than the deposit held.
        var fines = FinesRules.Round(owed.Where(charge => !FinesRules.LeavesDeposit(charge.DebitType)).Sum(charge => charge.Owed));
        var left = Math.Max(held - fines, 0m);
        var donated = Math.Min(termination.Donated ?? 0m, left);
        var handedBack = left - donated;

        List<int> named = [.. owed.Select(charge => charge.Id)];
        foreach (var (debitType, amount) in new[] { (DebitTypes.Donation, donated), (DebitTypes.DepositOut, handedBack) })
        {
            if (amount > 0m && owed.All(charge => charge.DebitType != debitType))
            {
                named.Add(await accounts.AddChargeAsync(patronId, debitType, amount, note: null, cancellationToken));
            }
        }

        await accounts.TakeFromDepositAsync(patronId, held, named, cancellationToken);
    }
}
