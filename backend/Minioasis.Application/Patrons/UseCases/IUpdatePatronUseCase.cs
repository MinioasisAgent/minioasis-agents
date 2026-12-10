using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Patrons.UseCases;

public interface IUpdatePatronUseCase
{
    Task<ApplicationResult<UpdatePatronResponse>> ExecuteAsync(UpdatePatronRequest request, CancellationToken cancellationToken);
}
