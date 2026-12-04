using Minioasis.Application.Members.Requests;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Members.UseCases;

public interface IAddMemberUseCase
{
    Task<ApplicationResult<AddMemberResponse>> ExecuteAsync(AddMemberRequest request, CancellationToken cancellationToken);
}
