using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Shared.UseCases;

/// <summary>
/// An Application operation that takes a request. Each use case class implements this interface, or
/// <see cref="IUseCase{TResponse}"/> when it takes no request, and is registered and injected as its concrete class
/// (AR-011).
/// </summary>
public interface IUseCase<TRequest, TResponse>
    where TResponse : class
{
    Task<ApplicationResult<TResponse>> ExecuteAsync(TRequest request, CancellationToken cancellationToken);
}
