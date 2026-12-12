using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Fines.UseCases;

public interface IUndeferChargeUseCase
{
    Task<ApplicationResult<FinesRecordedResponse>> UndeferAsync(ChargeDeferralRequest request, CancellationToken cancellationToken);
}
