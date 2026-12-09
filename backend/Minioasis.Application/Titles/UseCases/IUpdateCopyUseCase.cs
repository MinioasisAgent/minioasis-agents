using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

public interface IUpdateCopyUseCase
{
    Task<ApplicationResult<CopyChangedResponse>> ExecuteAsync(UpdateCopyRequest request, CancellationToken cancellationToken);
}
