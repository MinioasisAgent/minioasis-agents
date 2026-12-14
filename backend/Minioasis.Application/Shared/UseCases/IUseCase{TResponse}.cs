using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Shared.UseCases;

/// <summary>
/// An Application operation that takes no request, such as a list that has no filter. Each use case class implements
/// this interface, or <see cref="IUseCase{TRequest, TResponse}"/> when it takes a request, and is registered and
/// injected as its concrete class (AR-011).
/// </summary>
public interface IUseCase<TResponse>
    where TResponse : class
{
    Task<ApplicationResult<TResponse>> ExecuteAsync(CancellationToken cancellationToken);
}
