using Minioasis.Application.Memberships.Requests;
using Minioasis.Application.Memberships.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Memberships.UseCases;

public interface IUpgradeMembershipUseCase
{
    Task<ApplicationResult<UpgradeResponse>> ExecuteAsync(ChangeMembershipRequest request, CancellationToken cancellationToken);
}
