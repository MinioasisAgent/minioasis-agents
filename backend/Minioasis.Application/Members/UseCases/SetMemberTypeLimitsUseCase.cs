using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Errors;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Requests;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Members.UseCases;

/// <summary>
/// Changes the limits of a member type (brief 004, part 3): checks the five limits, reads Koha's patron categories,
/// answers "not found" unless a category that is not of the type "Staff" has exactly the code of the address, and
/// sets all five limits.
/// </summary>
internal sealed class SetMemberTypeLimitsUseCase(
    IListPatronCategoriesGateway categories,
    ISetMemberTypeLimitsGateway limits) : ISetMemberTypeLimitsUseCase
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<SetMemberTypeLimitsResponse>> ExecuteAsync(
        SetMemberTypeLimitsRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!MemberTypeLimits.TryCreate(request, out var memberTypeLimits, out var invalidField))
        {
            return Failure(MemberTypeRules.ErrorOf(invalidField));
        }

        var categoryList = await categories.ListPatronCategoriesAsync(cancellationToken);
        if (!categoryList.IsListed)
        {
            return Failure(ListRules.ErrorOf(categoryList.Outcome));
        }

        var memberType = MemberListRules.MemberTypes(categoryList.Entries)
            .FirstOrDefault(category => string.Equals(category.Code, request.Id, StringComparison.Ordinal));
        if (memberType is null)
        {
            return Failure(MemberTypeErrorDefinitions.NotFound);
        }

        var set = await limits.SetMemberTypeLimitsAsync(memberType.Code, memberTypeLimits, cancellationToken);
        return set == MemberTypeWriteOutcome.Written
            ? ApplicationResult<SetMemberTypeLimitsResponse>.Success(new SetMemberTypeLimitsResponse(memberType.Code))
            : Failure(MemberTypeRules.ErrorOf(set));
    }

    private static ApplicationResult<SetMemberTypeLimitsResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<SetMemberTypeLimitsResponse>.Failure(
            new ApplicationError(definition, MemberTypeOperationNames.SetLimits, NoMetadata));
}
