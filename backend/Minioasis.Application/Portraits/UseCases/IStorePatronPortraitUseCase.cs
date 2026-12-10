using Minioasis.Application.Portraits.Requests;
using Minioasis.Application.Portraits.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Portraits.UseCases;

public interface IStorePatronPortraitUseCase
{
    Task<ApplicationResult<PatronPortraitChangedResponse>> ExecuteAsync(
        StorePatronPortraitRequest request,
        CancellationToken cancellationToken);
}
