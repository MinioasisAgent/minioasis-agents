using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// Waives one whole charge (brief 022, rule 5).
/// </summary>
public interface IWaiveChargeUseCase
{
    Task<ApplicationResult<FinesRecordedResponse>> ExecuteAsync(WaiveChargeRequest request, CancellationToken cancellationToken);
}
