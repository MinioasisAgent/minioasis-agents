using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// Lists one page of a patron's payments, waivers, and other credits (brief 022, step 9).
/// </summary>
public interface IListPatronCreditsUseCase
{
    Task<ApplicationResult<CreditPageResponse>> ExecuteAsync(ListPatronCreditsRequest request, CancellationToken cancellationToken);
}
