using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Errors;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Members.UseCases;

/// <summary>
/// Lists the member types: the patron categories that are not of the category type "Staff", in the order of brief
/// 003, part 3, each with its membership length and the limits of its own circulation rules (brief 004, part 3).
/// </summary>
/// <remarks>
/// The categories are read first. When that read fails, the rules are not read.
/// </remarks>
internal sealed class ListMemberTypesUseCase(
    IListPatronCategoriesGateway gateway,
    IListMemberTypeLimitsGateway limitsGateway) : IListMemberTypesUseCase
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<IReadOnlyList<MemberTypeResponse>>> ExecuteAsync(CancellationToken cancellationToken)
    {
        var result = await gateway.ListPatronCategoriesAsync(cancellationToken);
        if (!result.IsListed)
        {
            return Failure(result.Outcome);
        }

        var rules = await limitsGateway.ListMemberTypeLimitsAsync(cancellationToken);
        if (!rules.IsListed)
        {
            return Failure(rules.Outcome);
        }

        var limitsByCode = new Dictionary<string, StoredMemberTypeLimits>(StringComparer.Ordinal);
        foreach (var entry in rules.Entries)
        {
            limitsByCode.TryAdd(entry.Code, entry.Limits);
        }

        var memberTypes = MemberListRules.MemberTypes(result.Entries)
            .Select(category => ToResponse(category, limitsByCode.GetValueOrDefault(category.Code, StoredMemberTypeLimits.NotSet)));
        return ApplicationResult<IReadOnlyList<MemberTypeResponse>>.Success(
            ListRules.Ordered(memberTypes, type => type.Name, type => type.Id));
    }

    private static MemberTypeResponse ToResponse(PatronCategory category, StoredMemberTypeLimits limits) =>
        new(
            category.Code,
            ListRules.NameOrCode(category.Name, category.Code),
            category.EnrolmentFee,
            category.MembershipMonths,
            limits.BookLimit,
            limits.LoanDays,
            limits.Renewals,
            limits.RenewalDays,
            limits.FinePerDay);

    private static ApplicationResult<IReadOnlyList<MemberTypeResponse>> Failure(ListOutcome outcome) =>
        ApplicationResult<IReadOnlyList<MemberTypeResponse>>.Failure(
            new ApplicationError(ListRules.ErrorOf(outcome), MemberOperationNames.ListTypes, NoMetadata));
}
