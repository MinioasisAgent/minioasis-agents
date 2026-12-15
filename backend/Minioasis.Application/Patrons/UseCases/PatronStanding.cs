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
/// Reads what a patron's status needs besides the patron's record: the deposit of the patron's type, the patron's
/// balance (brief 030, rule 2), and the fine so far of the patron's late books (brief 036, rule 1), and refuses a
/// service to a patron who is terminated or whose debts reach the deposit (brief 036, rule 3).
/// </summary>
public sealed class PatronStanding(
    IListPatronCategoriesGateway categories,
    IPatronAccountGateway accounts,
    LateFinesSoFarReader lateFines)
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    /// <summary>
    /// Returns the patron's status, or the error of a read that failed with the values of its placeholders.
    /// Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    internal async Task<(PatronStatus? Status, ApplicationErrorDefinition? Error, IReadOnlyDictionary<string, string> Metadata)> ReadStatusAsync(
        PatronId patronId,
        GetPatronResponse patron,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patron);

        var categoryList = await categories.ListPatronCategoriesAsync(cancellationToken);
        if (!categoryList.IsListed)
        {
            return (null, ListRules.ErrorOf(categoryList.Outcome), NoMetadata);
        }

        var account = await accounts.ReadAccountAsync(patronId, cancellationToken);
        if (!account.IsRead)
        {
            return (null, FinesRules.ErrorOf(account.Outcome), NoMetadata);
        }

        var (late, lateError) = await lateFines.OfPatronAsync(patronId, patron.PatronTypeId, cancellationToken);
        if (lateError is not null)
        {
            return (null, lateError, lateError == PatronErrorDefinitions.NotFound
                ? new Dictionary<string, string> { ["id"] = patronId.ToString() }
                : NoMetadata);
        }

        var deposit = categoryList.Entries
            .FirstOrDefault(category => string.Equals(category.Code, patron.PatronTypeId, StringComparison.Ordinal))
            ?.DepositOrZero ?? 0;
        return (PatronStatusRules.Of(patron.Termination, patron.Expired, account.Value.Balance, deposit, late!.Value), null, NoMetadata);
    }

    /// <summary>
    /// Brief 036, rule 3, before a checkout, a renewal of a loan, or a reservation writes: <c>patrons.terminated</c> for
    /// a terminated patron, <c>patrons.owes_deposit</c> for a patron suspended because of what the patron owes, and
    /// <c>patrons.late_books_reach_deposit</c> for one suspended because of the late books. An expired membership is
    /// left to the caller's own refusal, so nothing more is read for it. Returns no error when the service may go on.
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

        var (status, error, metadata) = await ReadStatusAsync(patronId, patron, cancellationToken);
        if (error is not null)
        {
            return (error, metadata);
        }

        return status!.SuspendedBecause switch
        {
            SuspensionReason.Owes => (PatronErrorDefinitions.OwesDeposit, PatronStatusRules.OwesDepositMetadata(status)),
            SuspensionReason.LateBooks => (PatronErrorDefinitions.LateBooksReachDeposit, PatronStatusRules.LateBooksMetadata(status)),
            _ => (null, NoMetadata),
        };
    }
}
