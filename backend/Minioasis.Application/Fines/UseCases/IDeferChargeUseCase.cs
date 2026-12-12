using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Fines.UseCases;

public interface IDeferChargeUseCase
{
    Task<ApplicationResult<FinesRecordedResponse>> DeferAsync(ChargeDeferralRequest request, CancellationToken cancellationToken);
}
