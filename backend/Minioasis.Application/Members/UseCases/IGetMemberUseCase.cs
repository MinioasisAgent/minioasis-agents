using Minioasis.Application.Members.Requests;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Members.UseCases;

public interface IGetMemberUseCase
{
    Task<ApplicationResult<GetMemberResponse>> ExecuteAsync(GetMemberRequest request, CancellationToken cancellationToken);
}
