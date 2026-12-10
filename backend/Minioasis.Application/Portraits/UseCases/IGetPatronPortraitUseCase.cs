using Minioasis.Application.Portraits.Requests;
using Minioasis.Application.Portraits.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Portraits.UseCases;

public interface IGetPatronPortraitUseCase
{
    Task<ApplicationResult<PatronPortraitImageResponse>> ExecuteAsync(
        GetPatronPortraitRequest request,
        CancellationToken cancellationToken);
}
