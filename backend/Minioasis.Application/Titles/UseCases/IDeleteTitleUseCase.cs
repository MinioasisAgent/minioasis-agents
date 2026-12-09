using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

public interface IDeleteTitleUseCase
{
    Task<ApplicationResult<TitleChangedResponse>> ExecuteAsync(DeleteTitleRequest request, CancellationToken cancellationToken);
}
