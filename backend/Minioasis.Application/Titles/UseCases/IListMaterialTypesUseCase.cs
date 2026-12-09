using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

public interface IListMaterialTypesUseCase
{
    Task<ApplicationResult<IReadOnlyList<MaterialTypeResponse>>> ExecuteAsync(CancellationToken cancellationToken);
}
