using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

public interface IMarkCopyFoundUseCase
{
    Task<ApplicationResult<CopyChangedResponse>> ExecuteAsync(MarkCopyFoundRequest request, CancellationToken cancellationToken);
}
