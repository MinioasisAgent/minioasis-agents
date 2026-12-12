using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// Lists one page of a patron's charges (brief 022, step 8).
/// </summary>
public interface IListPatronChargesUseCase
{
    Task<ApplicationResult<ChargePageResponse>> ExecuteAsync(ListPatronChargesRequest request, CancellationToken cancellationToken);
}
