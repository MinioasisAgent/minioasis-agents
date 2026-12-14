using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.UseCases;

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
        if (!patron.IsFound)
        {
            return (null, patron.Outcome switch
            {
                GetPatronOutcome.NotFound => PatronErrorDefinitions.NotFound,
                GetPatronOutcome.AuthenticationFailed => KohaErrorDefinitions.AuthenticationFailed,
                GetPatronOutcome.InvalidResponse => KohaErrorDefinitions.InvalidResponse,
                GetPatronOutcome.Unavailable => KohaErrorDefinitions.Unavailable,
                _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {patron.Outcome}."),
            });
        }

        if (patron.Patron.PatronTypeId is not { } categoryCode)
        {
            return (null, KohaErrorDefinitions.InvalidResponse);
        }

        var categoryList = await categories.ListPatronCategoriesAsync(cancellationToken);
        if (!categoryList.IsListed)
        {
            return (null, ListRules.ErrorOf(categoryList.Outcome));
        }

        return categoryList.Entries.Any(category =>
            category.IsStaff && string.Equals(category.Code, categoryCode, StringComparison.Ordinal))
            ? (null, PatronErrorDefinitions.NotFound)
            : (patron.Patron, null);
    }
}
