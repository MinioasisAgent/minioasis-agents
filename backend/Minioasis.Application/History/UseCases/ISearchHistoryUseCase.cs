using Minioasis.Application.History.Requests;
using Minioasis.Application.History.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.History.UseCases;

public interface ISearchHistoryUseCase
{
    Task<ApplicationResult<HistoryPageResponse>> ExecuteAsync(SearchHistoryRequest request, CancellationToken cancellationToken);
}
