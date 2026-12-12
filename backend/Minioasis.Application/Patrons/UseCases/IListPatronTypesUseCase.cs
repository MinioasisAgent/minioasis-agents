using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Patrons.UseCases;

public interface IListPatronTypesUseCase
{
    Task<ApplicationResult<IReadOnlyList<PatronTypeResponse>>> ExecuteAsync(CancellationToken cancellationToken);
}
