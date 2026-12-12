using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Patrons.UseCases;

public interface ISetPatronTypeLimitsUseCase
{
    Task<ApplicationResult<SetPatronTypeLimitsResponse>> ExecuteAsync(
        SetPatronTypeLimitsRequest request,
        CancellationToken cancellationToken);
}
