using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Errors;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Members.UseCases;

/// <summary>
/// Lists the member types: the patron categories that are not of the category type "Staff", in the order of brief
/// 003, part 3.
/// </summary>
internal sealed class ListMemberTypesUseCase(IListPatronCategoriesGateway gateway) : IListMemberTypesUseCase
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<IReadOnlyList<MemberTypeResponse>>> ExecuteAsync(CancellationToken cancellationToken)
    {
        var result = await gateway.ListPatronCategoriesAsync(cancellationToken);
        if (!result.IsListed)
        {
            return ApplicationResult<IReadOnlyList<MemberTypeResponse>>.Failure(
                new ApplicationError(MemberListRules.ErrorOf(result.Outcome), MemberOperationNames.ListTypes, NoMetadata));
        }

        var memberTypes = MemberListRules.MemberTypes(result.Entries)
            .Select(category => new MemberTypeResponse(
                category.Code,
                MemberListRules.NameOrCode(category.Name, category.Code),
                category.EnrolmentFee));
        return ApplicationResult<IReadOnlyList<MemberTypeResponse>>.Success(
            MemberListRules.Ordered(memberTypes, type => type.Name, type => type.Id));
    }
}
