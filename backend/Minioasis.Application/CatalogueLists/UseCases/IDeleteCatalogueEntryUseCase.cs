using Minioasis.Application.CatalogueLists.Requests;
using Minioasis.Application.CatalogueLists.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.CatalogueLists.UseCases;

public interface IDeleteCatalogueEntryUseCase
{
    Task<ApplicationResult<CatalogueEntryDeletedResponse>> ExecuteAsync(DeleteCatalogueEntryRequest request, CancellationToken cancellationToken);
}
