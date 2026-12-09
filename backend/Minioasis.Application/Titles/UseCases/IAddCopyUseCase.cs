using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

public interface IAddCopyUseCase
{
    Task<ApplicationResult<CopyResponse>> ExecuteAsync(AddCopyRequest request, CancellationToken cancellationToken);
}
