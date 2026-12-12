using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Patrons.UseCases;

public interface IGetPatronUseCase
{
    Task<ApplicationResult<GetPatronResponse>> ExecuteAsync(GetPatronRequest request, CancellationToken cancellationToken);
}
