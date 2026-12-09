using Minioasis.Application.Members.Requests;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Members.UseCases;

public interface IUpdateMemberUseCase
{
    Task<ApplicationResult<UpdateMemberResponse>> ExecuteAsync(UpdateMemberRequest request, CancellationToken cancellationToken);
}
