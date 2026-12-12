using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Patrons.UseCases;

/// <summary>
/// Lists the groups, in the order of brief 003, part 3.
/// </summary>
internal sealed class ListPatronGroupsUseCase(IListPatronGroupsGateway gateway) : IListPatronGroupsUseCase
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<IReadOnlyList<PatronGroupResponse>>> ExecuteAsync(CancellationToken cancellationToken)
    {
        var result = await gateway.ListPatronGroupsAsync(cancellationToken);
        if (!result.IsListed)
        {
            return ApplicationResult<IReadOnlyList<PatronGroupResponse>>.Failure(
                new ApplicationError(ListRules.ErrorOf(result.Outcome), PatronOperationNames.ListGroups, NoMetadata));
        }

        var groups = result.Entries.Select(group => new PatronGroupResponse(
            group.Code,
            ListRules.NameOrCode(group.Description, group.Code)));
        return ApplicationResult<IReadOnlyList<PatronGroupResponse>>.Success(
            ListRules.Ordered(groups, group => group.Name, group => group.Id));
    }
}
