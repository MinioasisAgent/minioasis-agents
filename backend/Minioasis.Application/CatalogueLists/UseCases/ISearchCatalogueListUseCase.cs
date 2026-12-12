using Minioasis.Application.CatalogueLists.Requests;
using Minioasis.Application.CatalogueLists.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.CatalogueLists.UseCases;

public interface ISearchCatalogueListUseCase
{
    Task<ApplicationResult<CatalogueListPageResponse>> ExecuteAsync(SearchCatalogueListRequest request, CancellationToken cancellationToken);
}
