using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Errors;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Members.UseCases;

/// <summary>
/// Lists the groups, in the order of brief 003, part 3.
/// </summary>
internal sealed class ListMemberGroupsUseCase(IListMemberGroupsGateway gateway) : IListMemberGroupsUseCase
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<IReadOnlyList<MemberGroupResponse>>> ExecuteAsync(CancellationToken cancellationToken)
    {
        var result = await gateway.ListMemberGroupsAsync(cancellationToken);
        if (!result.IsListed)
        {
            return ApplicationResult<IReadOnlyList<MemberGroupResponse>>.Failure(
                new ApplicationError(ListRules.ErrorOf(result.Outcome), MemberOperationNames.ListGroups, NoMetadata));
        }

        var groups = result.Entries.Select(group => new MemberGroupResponse(
            group.Code,
            ListRules.NameOrCode(group.Description, group.Code)));
        return ApplicationResult<IReadOnlyList<MemberGroupResponse>>.Success(
            ListRules.Ordered(groups, group => group.Name, group => group.Id));
    }
}
