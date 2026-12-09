using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

public interface IGetTitleUseCase
{
    Task<ApplicationResult<TitleResponse>> ExecuteAsync(GetTitleRequest request, CancellationToken cancellationToken);
}
