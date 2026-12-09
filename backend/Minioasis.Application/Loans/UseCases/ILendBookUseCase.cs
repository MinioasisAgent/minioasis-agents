using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Loans.UseCases;

public interface ILendBookUseCase
{
    Task<ApplicationResult<LoanResponse>> ExecuteAsync(LendBookRequest request, CancellationToken cancellationToken);
}
