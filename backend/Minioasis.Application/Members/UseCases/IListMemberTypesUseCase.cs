using Minioasis.Application.Members.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Members.UseCases;

public interface IListMemberTypesUseCase
{
    Task<ApplicationResult<IReadOnlyList<MemberTypeResponse>>> ExecuteAsync(CancellationToken cancellationToken);
}
