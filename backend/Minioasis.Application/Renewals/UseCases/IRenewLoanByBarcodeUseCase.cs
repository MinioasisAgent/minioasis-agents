using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Renewals.Requests;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Renewals.UseCases;

public interface IRenewLoanByBarcodeUseCase
{
    Task<ApplicationResult<LoanResponse>> ExecuteAsync(RenewLoanByBarcodeRequest request, CancellationToken cancellationToken);
}
