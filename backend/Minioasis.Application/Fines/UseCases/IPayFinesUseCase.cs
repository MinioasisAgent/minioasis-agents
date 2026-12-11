using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// Records payment of the whole amount that a patron owes (brief 022, rule 4).
/// </summary>
public interface IPayFinesUseCase
{
    Task<ApplicationResult<FinesRecordedResponse>> ExecuteAsync(PayFinesRequest request, CancellationToken cancellationToken);
}
