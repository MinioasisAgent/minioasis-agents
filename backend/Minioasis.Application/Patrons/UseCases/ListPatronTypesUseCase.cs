using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Patrons.UseCases;

/// <summary>
/// Lists the patron types: the patron categories that are not of the category type "Staff", in the order of brief
/// 003, part 3, each with its membership length and the limits of its own circulation rules (brief 004, part 3).
/// </summary>
/// <remarks>
/// The categories are read first. When that read fails, the rules are not read.
/// </remarks>
public sealed class ListPatronTypesUseCase(
    IListPatronCategoriesGateway gateway,
    IListPatronTypeLimitsGateway limitsGateway,
    LibraryCalendar calendar) : IUseCase<IReadOnlyList<PatronTypeResponse>>
{
    public async Task<ApplicationResult<IReadOnlyList<PatronTypeResponse>>> ExecuteAsync(CancellationToken cancellationToken)
    {
        var result = await gateway.ListPatronCategoriesAsync(cancellationToken);
        var rules = await limitsGateway.ListPatronTypeLimitsAsync(cancellationToken);
        var limitsByCode = new Dictionary<string, StoredPatronTypeLimits>(StringComparer.Ordinal);
        foreach (var entry in rules)
        {
            limitsByCode.TryAdd(entry.Code, entry.Limits);
        }

        var today = calendar.Today();
        var patronTypes = PatronListRules.PatronTypes(result)
            .Select(category => ToResponse(
                category,
                limitsByCode.GetValueOrDefault(category.Code, StoredPatronTypeLimits.NotSet),
                today));
        return ApplicationResult<IReadOnlyList<PatronTypeResponse>>.Success(
            ListRules.Ordered(patronTypes, type => type.Name, type => type.Id));
    }

    private static PatronTypeResponse ToResponse(PatronCategory category, StoredPatronTypeLimits limits, DateOnly today) =>
        new(
            category.Code,
            ListRules.NameOrCode(category.Name, category.Code),
            category.EnrolmentFee,
            category.MembershipMonths,
            limits.BookLimit,
            limits.LoanDays,
            limits.Renewals,
            limits.RenewalDays,
            limits.FinePerDay,
            limits.ReservationsAllowed,
            limits.PickupDays,
            PatronMembership.StartingOn(today, category.MembershipMonths)?.ExpiryDate,
            category.Deposit);
}
