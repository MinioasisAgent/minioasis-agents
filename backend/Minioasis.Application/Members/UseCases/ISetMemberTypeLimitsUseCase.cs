using Minioasis.Application.Members.Requests;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Members.UseCases;

public interface ISetMemberTypeLimitsUseCase
{
    Task<ApplicationResult<SetMemberTypeLimitsResponse>> ExecuteAsync(
        SetMemberTypeLimitsRequest request,
        CancellationToken cancellationToken);
}
