using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Errors;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Policies;
using Minioasis.Application.Members.Requests;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Members.UseCases;

/// <summary>
/// Adds a member type (brief 004, part 3): checks every field, reads Koha's patron categories, refuses a name that a
/// member type already has, derives the code, creates the patron category, and sets its circulation rules.
/// </summary>
/// <remarks>
/// The answer holds the values of the request, not of Koha's answers. When the rules fail after the create, the
/// category stays in Koha without rules of its own, and the client gets the failure (brief 004, part 8).
/// </remarks>
internal sealed class AddMemberTypeUseCase(
    IListPatronCategoriesGateway categories,
    IAddPatronCategoryGateway patronCategories,
    ISetMemberTypeLimitsGateway limits) : IAddMemberTypeUseCase
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<MemberTypeResponse>> ExecuteAsync(
        AddMemberTypeRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!NewMemberType.TryCreate(request, out var memberType, out var invalidField))
        {
            return Failure(MemberTypeRules.ErrorOf(invalidField));
        }

        var categoryList = await categories.ListPatronCategoriesAsync(cancellationToken);
        if (!categoryList.IsListed)
        {
            return Failure(ListRules.ErrorOf(categoryList.Outcome));
        }

        var memberTypeNames = MemberListRules.MemberTypes(categoryList.Entries)
            .Select(category => ListRules.NameOrCode(category.Name, category.Code));
        if (MemberTypeNamePolicy.IsTaken(memberType.Name, memberTypeNames))
        {
            return Failure(MemberTypeErrorDefinitions.NameTaken);
        }

        var code = MemberTypeCodePolicy.Derive(memberType.Name, categoryList.Entries.Select(category => category.Code));

        var created = await patronCategories.AddPatronCategoryAsync(code, memberType, cancellationToken);
        if (created != MemberTypeWriteOutcome.Written)
        {
            return Failure(MemberTypeRules.ErrorOf(created));
        }

        var set = await limits.SetMemberTypeLimitsAsync(code, memberType.Limits, cancellationToken);
        if (set != MemberTypeWriteOutcome.Written)
        {
            return Failure(MemberTypeRules.ErrorOf(set));
        }

        return ApplicationResult<MemberTypeResponse>.Success(new MemberTypeResponse(
            code,
            memberType.Name,
            memberType.EnrolmentFee,
            memberType.MembershipMonths,
            memberType.Limits.BookLimit,
            memberType.Limits.LoanDays,
            memberType.Limits.Renewals,
            memberType.Limits.RenewalDays,
            memberType.Limits.FinePerDay));
    }

    private static ApplicationResult<MemberTypeResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<MemberTypeResponse>.Failure(new ApplicationError(definition, MemberTypeOperationNames.Add, NoMetadata));
}
