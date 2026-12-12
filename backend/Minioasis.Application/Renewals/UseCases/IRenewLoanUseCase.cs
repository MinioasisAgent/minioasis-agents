using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Renewals.Requests;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Renewals.UseCases;

public interface IRenewLoanUseCase
{
    Task<ApplicationResult<LoanResponse>> ExecuteAsync(RenewLoanRequest request, CancellationToken cancellationToken);
}
