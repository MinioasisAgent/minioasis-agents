using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Patrons.UseCases;

public interface IAddPatronTypeUseCase
{
    Task<ApplicationResult<PatronTypeResponse>> ExecuteAsync(AddPatronTypeRequest request, CancellationToken cancellationToken);
}
