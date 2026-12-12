using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Loans.UseCases;

public interface IListPatronLoansUseCase
{
    Task<ApplicationResult<PatronLoansResponse>> ExecuteAsync(ListPatronLoansRequest request, CancellationToken cancellationToken);
}
