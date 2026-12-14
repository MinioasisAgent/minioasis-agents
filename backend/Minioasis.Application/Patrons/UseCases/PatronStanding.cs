using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.UseCases;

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
    /// Returns the patron's status, or the error of a read that failed. Cancellation by the caller is thrown as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    internal async Task<(PatronStatus? Status, ApplicationErrorDefinition? Error)> ReadStatusAsync(
        PatronId patronId,
        GetPatronResponse patron,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patron);

        var categoryList = await categories.ListPatronCategoriesAsync(cancellationToken);
        if (!categoryList.IsListed)
        {
            return (null, ListRules.ErrorOf(categoryList.Outcome));
        }

        var account = await accounts.ReadAccountAsync(patronId, cancellationToken);
        if (!account.IsRead)
        {
            return (null, FinesRules.ErrorOf(account.Outcome));
        }

        var deposit = categoryList.Entries
            .FirstOrDefault(category => string.Equals(category.Code, patron.PatronTypeId, StringComparison.Ordinal))
            ?.DepositOrZero ?? 0;
        return (PatronStatusRules.Of(patron.Termination, patron.Expired, account.Value.Balance, deposit), null);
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
        ArgumentNullException.ThrowIfNull(patron);

        if (patron.Termination is not null)
        {
            return (PatronErrorDefinitions.Terminated, NoMetadata);
        }

        if (patron.Expired)
        {
            return (null, NoMetadata);
        }

        var (status, error) = await ReadStatusAsync(patronId, patron, cancellationToken);
        if (error is not null)
        {
            return (error, NoMetadata);
        }

        return status!.OwesDeposit
            ? (PatronErrorDefinitions.OwesDeposit, PatronStatusRules.OwesDepositMetadata(status))
            : (null, NoMetadata);
    }
}
