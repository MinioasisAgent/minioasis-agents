using Minioasis.Application.Returns.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Returns.UseCases;

public interface IListRecentReturnsUseCase
{
    Task<ApplicationResult<RecentReturnsResponse>> ExecuteAsync(CancellationToken cancellationToken);
}
