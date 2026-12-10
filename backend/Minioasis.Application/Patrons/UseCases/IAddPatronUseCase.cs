using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Patrons.UseCases;

public interface IAddPatronUseCase
{
    Task<ApplicationResult<AddPatronResponse>> ExecuteAsync(AddPatronRequest request, CancellationToken cancellationToken);
}
