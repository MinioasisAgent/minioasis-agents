using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Patrons.UseCases;

public interface IListPatronGroupsUseCase
{
    Task<ApplicationResult<IReadOnlyList<PatronGroupResponse>>> ExecuteAsync(CancellationToken cancellationToken);
}
