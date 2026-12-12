using Minioasis.Application.CatalogueLists.Requests;
using Minioasis.Application.CatalogueLists.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.CatalogueLists.UseCases;

public interface IAddCatalogueEntryUseCase
{
    Task<ApplicationResult<CatalogueEntryResponse>> ExecuteAsync(AddCatalogueEntryRequest request, CancellationToken cancellationToken);
}
