using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Errors;
using System.Globalization;

namespace Minioasis.Application.Patrons.UseCases;

/// <summary>
/// Reads what a patron's status needs besides the patron's record: the deposit of the patron's type and the patron's
/// balance (brief 030, rule 2), and refuses a service to a patron who is terminated or owes at least the deposit
/// (rule 3).
/// </summary>
public sealed class PatronStanding(IListPatronCategoriesGateway categories, IPatronAccountGateway accounts)
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    /// <summary>
    /// Returns the patron's status. A failure of Koha is thrown as <see cref="KohaFailedException"/>, and cancellation
    /// by the caller as <see cref="OperationCanceledException"/>.
    /// </summary>
    internal async Task<PatronStatus> ReadStatusAsync(
        PatronId patronId,
        GetPatronResponse patron,
        CancellationToken cancellationToken)
    {
        var categoryList = await categories.ListPatronCategoriesAsync(cancellationToken);
        var account = await accounts.ReadAccountAsync(patronId, cancellationToken);
        var deposit = categoryList
            .FirstOrDefault(category => string.Equals(category.Code, patron.PatronTypeId, StringComparison.Ordinal))
            ?.DepositOrZero ?? 0;
        return PatronStatusRules.Of(patron.Termination, patron.Expired, account.Balance, deposit);
    }

    /// <summary>
    /// Rule 3, before a checkout, a renewal of a loan, or a reservation writes: <c>patrons.terminated</c> for a
    /// terminated patron, and <c>patrons.owes_deposit</c> for a patron who owes at least the deposit. An expired
    /// membership is left to the caller's own refusal, so nothing more is read for it. Returns no error when the
    /// service may go on.
    /// </summary>
    internal async Task<(ApplicationErrorDefinition? Error, IReadOnlyDictionary<string, string> Metadata)> RefusalAsync(
        PatronId patronId,
        GetPatronResponse patron,
        CancellationToken cancellationToken)
    {
        if (patron.Termination is not null)
        {
            return (PatronErrorDefinitions.Terminated, NoMetadata);
        }

        if (patron.Expired)
        {
            return (null, NoMetadata);
        }

        var status = await ReadStatusAsync(patronId, patron, cancellationToken);
        return status.OwesDeposit
            ? (PatronErrorDefinitions.OwesDeposit, new Dictionary<string, string>
            {
                ["owed"] = status.Owed.ToString("0.00", CultureInfo.InvariantCulture),
                ["deposit"] = status.Deposit.ToString("0.00", CultureInfo.InvariantCulture),
            })
            : (null, NoMetadata);
    }
}
