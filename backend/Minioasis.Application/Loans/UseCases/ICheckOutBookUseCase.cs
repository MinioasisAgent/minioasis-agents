using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Loans.UseCases;

public interface ICheckOutBookUseCase
{
    Task<ApplicationResult<LoanResponse>> ExecuteAsync(CheckOutBookRequest request, CancellationToken cancellationToken);
}
