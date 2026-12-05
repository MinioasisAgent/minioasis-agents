using Minioasis.Application.Members.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Members.UseCases;

public interface IListMemberGroupsUseCase
{
    Task<ApplicationResult<IReadOnlyList<MemberGroupResponse>>> ExecuteAsync(CancellationToken cancellationToken);
}
