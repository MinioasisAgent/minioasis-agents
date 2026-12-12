using Minioasis.Application.Memberships.Requests;
using Minioasis.Application.Memberships.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Memberships.UseCases;

public interface IRenewMembershipUseCase
{
    Task<ApplicationResult<RenewalResponse>> ExecuteAsync(ChangeMembershipRequest request, CancellationToken cancellationToken);
}
