using Minioasis.Application.Memberships.Abstractions;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Memberships.UseCases;

/// <summary>
/// Reads the patron categories and the patron's membership before every membership operation, and refuses a patron
/// whom Koha does not hold or whose category has the type "Staff", such as the service account (brief 029, rule 10).
/// </summary>
public sealed class MembershipReader(IListPatronCategoriesGateway categories, IMembershipGateway memberships)
{
    /// <summary>
    /// Returns what the operation needs, or the error that stops it. Cancellation by the caller is thrown as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    internal async Task<(MembershipContext? Context, ApplicationErrorDefinition? Error)> ReadAsync(
        PatronId patronId,
        CancellationToken cancellationToken)
    {
        var categoryList = await categories.ListPatronCategoriesAsync(cancellationToken);
        var membership = await memberships.ReadMembershipAsync(patronId, cancellationToken);
        if (membership is null)
        {
            return (null, PatronErrorDefinitions.NotFound);
        }

        var category = categoryList.FirstOrDefault(entry =>
            string.Equals(entry.Code, membership.CategoryCode, StringComparison.Ordinal));
        if (category is { IsStaff: true })
        {
            return (null, PatronErrorDefinitions.NotFound);
        }

        // Koha refuses a patron whose category it does not hold, so a missing category is an answer that cannot be used.
        if (category is null)
        {
            return (null, KohaErrorDefinitions.InvalidResponse);
        }

        var patronTypes = ListRules.Ordered(
            PatronListRules.PatronTypes(categoryList),
            MembershipRules.Name,
            type => type.Code);
        return (new MembershipContext(patronTypes, membership, category), null);
    }
}
