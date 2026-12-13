using Minioasis.Application.Memberships.Requests;
using Minioasis.Application.Memberships.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Memberships.UseCases;

public interface IListRenewalOptionsUseCase
{
    Task<ApplicationResult<RenewalOptionsResponse>> ExecuteAsync(MembershipOptionsRequest request, CancellationToken cancellationToken);
}
