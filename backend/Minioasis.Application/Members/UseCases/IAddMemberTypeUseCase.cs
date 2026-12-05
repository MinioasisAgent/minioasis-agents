using Minioasis.Application.Members.Requests;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Members.UseCases;

public interface IAddMemberTypeUseCase
{
    Task<ApplicationResult<MemberTypeResponse>> ExecuteAsync(AddMemberTypeRequest request, CancellationToken cancellationToken);
}
