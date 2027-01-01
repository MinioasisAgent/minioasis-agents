using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// Reads the patron and the patron categories before every fines operation, and refuses a patron whom Koha does not
/// hold or whose category has the type "Staff", such as the service account (brief 022, part 3, rule 1).
/// </summary>
public sealed class FinesPatronReader(IGetPatronGateway patrons, IListPatronCategoriesGateway categories)
{
    /// <summary>
    /// Returns the patron's record, which has a category, or the error that stops the operation. Cancellation by the
    /// caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    internal async Task<(GetPatronResponse? Patron, ApplicationErrorDefinition? Error)> ReadAsync(
        PatronId patronId,
        CancellationToken cancellationToken)
    {
        var (patron, _, error) = await ReadWithDepositDueAsync(patronId, cancellationToken);
        return (patron, error);
    }

    /// <summary>
    /// Returns what <see cref="ReadAsync"/> returns, and the deposit due, from the same read of the patron categories:
    /// the deposit of the patron's type, or of the booked type when one is booked, and 0 for a terminated patron (brief
    /// 060, parts 2 and 3).
    /// </summary>
    internal async Task<(GetPatronResponse? Patron, int DepositDue, ApplicationErrorDefinition? Error)> ReadWithDepositDueAsync(
        PatronId patronId,
        CancellationToken cancellationToken)
    {
        var patron = await patrons.GetPatronAsync(patronId, cancellationToken);
        if (patron is null)
        {
            return (null, 0, PatronErrorDefinitions.NotFound);
        }

        if (patron.PatronTypeId is not { } categoryCode)
        {
            return (null, 0, KohaErrorDefinitions.InvalidResponse);
        }

        var categoryList = await categories.ListPatronCategoriesAsync(cancellationToken);
        var category = categoryList.FirstOrDefault(candidate => string.Equals(candidate.Code, categoryCode, StringComparison.Ordinal));
        if (category is { IsStaff: true })
        {
            return (null, 0, PatronErrorDefinitions.NotFound);
        }

        // A booked type that Koha no longer holds cannot start, so the current type decides.
        var booked = categoryList.FirstOrDefault(candidate => string.Equals(candidate.Code, patron.NextPatronTypeId, StringComparison.Ordinal));
        return (patron, patron.Termination is null ? (booked ?? category)?.DepositOrZero ?? 0 : 0, null);
    }
}
