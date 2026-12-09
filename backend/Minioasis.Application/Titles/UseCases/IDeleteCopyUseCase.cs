using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

public interface IDeleteCopyUseCase
{
    Task<ApplicationResult<CopyChangedResponse>> ExecuteAsync(DeleteCopyRequest request, CancellationToken cancellationToken);
}
