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
        var patron = await patrons.GetPatronAsync(patronId, cancellationToken);
        if (patron is null)
        {
            return (null, PatronErrorDefinitions.NotFound);
        }

        if (patron.PatronTypeId is not { } categoryCode)
        {
            return (null, KohaErrorDefinitions.InvalidResponse);
        }

        var categoryList = await categories.ListPatronCategoriesAsync(cancellationToken);
        return categoryList.Any(category =>
            category.IsStaff && string.Equals(category.Code, categoryCode, StringComparison.Ordinal))
            ? (null, PatronErrorDefinitions.NotFound)
            : (patron, null);
    }
}
