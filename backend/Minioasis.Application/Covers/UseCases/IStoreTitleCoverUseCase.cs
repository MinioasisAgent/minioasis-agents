using Minioasis.Application.Covers.Requests;
using Minioasis.Application.Covers.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Covers.UseCases;

public interface IStoreTitleCoverUseCase
{
    Task<ApplicationResult<TitleCoverChangedResponse>> ExecuteAsync(
        StoreTitleCoverRequest request,
        CancellationToken cancellationToken);
}
