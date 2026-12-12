using Minioasis.Application.Portraits.Requests;
using Minioasis.Application.Portraits.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Portraits.UseCases;

public interface IDeletePatronPortraitUseCase
{
    Task<ApplicationResult<PatronPortraitChangedResponse>> ExecuteAsync(
        DeletePatronPortraitRequest request,
        CancellationToken cancellationToken);
}
