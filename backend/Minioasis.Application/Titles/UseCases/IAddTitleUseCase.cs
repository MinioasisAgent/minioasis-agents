using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

public interface IAddTitleUseCase
{
    Task<ApplicationResult<TitleCreatedResponse>> ExecuteAsync(AddTitleRequest request, CancellationToken cancellationToken);
}
