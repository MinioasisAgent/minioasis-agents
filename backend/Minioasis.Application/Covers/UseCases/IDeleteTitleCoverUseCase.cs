using Minioasis.Application.Covers.Requests;
using Minioasis.Application.Covers.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Covers.UseCases;

public interface IDeleteTitleCoverUseCase
{
    Task<ApplicationResult<TitleCoverChangedResponse>> ExecuteAsync(
        DeleteTitleCoverRequest request,
        CancellationToken cancellationToken);
}
