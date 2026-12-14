using Minioasis.Application.Memberships.Abstractions;
using Minioasis.Application.Memberships.Outcomes;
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
        if (!categoryList.IsListed)
        {
            return (null, ListRules.ErrorOf(categoryList.Outcome));
        }

        var membership = await memberships.ReadMembershipAsync(patronId, cancellationToken);
        if (!membership.IsDone)
        {
            return (null, ErrorOf(membership.Outcome));
        }

        var category = categoryList.Entries.FirstOrDefault(entry =>
            string.Equals(entry.Code, membership.Value.CategoryCode, StringComparison.Ordinal));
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
            PatronListRules.PatronTypes(categoryList.Entries),
            MembershipRules.Name,
            type => type.Code);
        return (new MembershipContext(patronTypes, membership.Value, category), null);
    }

    /// <summary>The error of a failed gateway call; a write never answers "not found".</summary>
    internal static ApplicationErrorDefinition ErrorOf(MembershipGatewayOutcome outcome) => outcome switch
    {
        MembershipGatewayOutcome.NotFound => PatronErrorDefinitions.NotFound,
        MembershipGatewayOutcome.AuthenticationFailed => KohaErrorDefinitions.AuthenticationFailed,
        MembershipGatewayOutcome.InvalidResponse => KohaErrorDefinitions.InvalidResponse,
        MembershipGatewayOutcome.Unavailable => KohaErrorDefinitions.Unavailable,
        _ => throw new InvalidOperationException($"The gateway returned the unexpected outcome {outcome}."),
    };
}
