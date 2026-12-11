using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// Shows what a patron owes, the unapplied credit, and the estimate for late books (brief 022).
/// </summary>
public interface IGetPatronFinesUseCase
{
    Task<ApplicationResult<PatronFinesResponse>> ExecuteAsync(GetPatronFinesRequest request, CancellationToken cancellationToken);
}
