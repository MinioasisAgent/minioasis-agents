using Minioasis.Application.Returns.Requests;
using Minioasis.Application.Returns.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Returns.UseCases;

public interface IReturnBookUseCase
{
    Task<ApplicationResult<BookReturnResponse>> ExecuteAsync(ReturnBookRequest request, CancellationToken cancellationToken);
}
