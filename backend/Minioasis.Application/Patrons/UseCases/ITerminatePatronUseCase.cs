using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Patrons.UseCases;

public interface ITerminatePatronUseCase
{
    Task<ApplicationResult<TerminationResponse>> ExecuteAsync(TerminatePatronRequest request, CancellationToken cancellationToken);
}
