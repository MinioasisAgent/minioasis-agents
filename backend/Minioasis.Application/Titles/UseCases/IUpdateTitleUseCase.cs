using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

public interface IUpdateTitleUseCase
{
    Task<ApplicationResult<TitleChangedResponse>> ExecuteAsync(UpdateTitleRequest request, CancellationToken cancellationToken);
}
