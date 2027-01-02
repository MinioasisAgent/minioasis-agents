using Minioasis.Application.Deposits.Models;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Deposits.UseCases;

/// <summary>
/// Reads a patron's deposit and the corrections of the patron's entries from the patron's account, never from the
/// patron type (brief 060, rule 1; brief 061, rules 2 and 5).
/// </summary>
public sealed class DepositReader(IPatronAccountGateway accounts)
{
    /// <summary>
    /// Reads every entry that <see cref="PatronDeposit"/> needs, wherever it stands in the account. A failure of Koha is
    /// thrown as <see cref="Shared.Errors.KohaFailedException"/>, and cancellation by the caller as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    internal async Task<PatronDeposit> ReadAsync(PatronId patronId, CancellationToken cancellationToken) =>
        new(
            await accounts.ListLedgerChargesAsync(patronId, cancellationToken),
            await accounts.ListLedgerCreditsAsync(patronId, cancellationToken));
}
