using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

public interface ISearchTitlesUseCase
{
    Task<ApplicationResult<TitleSearchResponse>> ExecuteAsync(SearchTitlesRequest request, CancellationToken cancellationToken);
}
