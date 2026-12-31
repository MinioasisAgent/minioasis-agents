using Minioasis.Application.Deposits.Models;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Deposits.UseCases;

/// <summary>
/// Reads a patron's deposit from the entries of the patron's account, never from the patron type (brief 060, rule 1).
/// </summary>
public sealed class DepositReader(IPatronAccountGateway accounts)
{
    /// <summary>
    /// Rule 1: the deposit held is what was paid of the <c>DEPOSIT</c> charges, minus every <c>FROM_DEPOSIT</c> credit.
    /// A failure of Koha is thrown as <see cref="Shared.Errors.KohaFailedException"/>, and cancellation by the caller
    /// as <see cref="OperationCanceledException"/>.
    /// </summary>
    internal async Task<PatronDeposit> ReadAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        var charges = await accounts.ListDepositChargesAsync(patronId, cancellationToken);
        var taken = await accounts.ListTakenFromDepositAsync(patronId, cancellationToken);

        var collected = charges.Where(charge => charge.DebitType == DebitTypes.Deposit).ToList();
        return new PatronDeposit(
            FinesRules.Round(collected.Sum(charge => charge.Amount - charge.Owed) - taken.Sum(credit => credit.Amount)),
            FinesRules.Round(collected.Sum(charge => charge.Owed)),
            [.. charges.Where(charge => FinesRules.LeavesDeposit(charge.DebitType) && FinesRules.Round(charge.Owed) > 0m)]);
    }
}
