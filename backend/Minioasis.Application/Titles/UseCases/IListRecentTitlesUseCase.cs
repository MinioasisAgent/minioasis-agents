using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

public interface IListRecentTitlesUseCase
{
    Task<ApplicationResult<IReadOnlyList<RecentTitleResponse>>> ExecuteAsync(CancellationToken cancellationToken);
}
