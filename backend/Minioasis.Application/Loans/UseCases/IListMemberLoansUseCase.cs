using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Loans.UseCases;

public interface IListMemberLoansUseCase
{
    Task<ApplicationResult<MemberLoansResponse>> ExecuteAsync(ListMemberLoansRequest request, CancellationToken cancellationToken);
}
