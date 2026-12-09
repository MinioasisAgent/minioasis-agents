using Minioasis.Application.Covers.Requests;
using Minioasis.Application.Covers.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Covers.UseCases;

public interface IGetTitleCoverUseCase
{
    Task<ApplicationResult<TitleCoverImageResponse>> ExecuteAsync(
        GetTitleCoverRequest request,
        CancellationToken cancellationToken);
}
