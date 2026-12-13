using Minioasis.Application.Memberships.Requests;
using Minioasis.Application.Memberships.Responses;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Memberships.UseCases;

public interface IListUpgradeOptionsUseCase
{
    Task<ApplicationResult<UpgradeOptionsResponse>> ExecuteAsync(MembershipOptionsRequest request, CancellationToken cancellationToken);
}
