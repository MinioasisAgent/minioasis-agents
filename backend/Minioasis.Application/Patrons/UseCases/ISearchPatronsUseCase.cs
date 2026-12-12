using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Patrons.UseCases;

public interface ISearchPatronsUseCase
{
    Task<ApplicationResult<PatronSearchResponse>> ExecuteAsync(SearchPatronsRequest request, CancellationToken cancellationToken);
}
