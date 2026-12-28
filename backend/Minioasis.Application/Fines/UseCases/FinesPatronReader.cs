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
        var (patron, _, error) = await ReadWithDepositAsync(patronId, cancellationToken);
        return (patron, error);
    }

    /// <summary>
    /// Returns what <see cref="ReadAsync"/> returns, and the deposit of the patron's type, 0 when Koha holds none (brief
    /// 030, rule 1), from the same read of the patron categories.
    /// </summary>
    internal async Task<(GetPatronResponse? Patron, int Deposit, ApplicationErrorDefinition? Error)> ReadWithDepositAsync(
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
        return category is { IsStaff: true }
            ? (null, 0, PatronErrorDefinitions.NotFound)
            : (patron, category?.DepositOrZero ?? 0, null);
    }
}
