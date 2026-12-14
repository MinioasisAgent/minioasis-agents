using Minioasis.Application.CatalogueLists.Requests;
using Minioasis.Application.CatalogueLists.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.CatalogueLists.UseCases;

public interface IRenameCatalogueEntryUseCase
{
    Task<ApplicationResult<CatalogueEntryResponse>> ExecuteAsync(RenameCatalogueEntryRequest request, CancellationToken cancellationToken);
}
