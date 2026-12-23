using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// Withdraws a copy (brief 055, <c>withdrawCopy</c>). The steps are <see cref="CopyWithdrawnStatusChange"/>, which
/// putting a copy back shares.
/// </summary>
public sealed class WithdrawCopyUseCase(CopyWithdrawnStatusChange change) : IUseCase<WithdrawCopyRequest, CopyChangedResponse>
{
    public Task<ApplicationResult<CopyChangedResponse>> ExecuteAsync(WithdrawCopyRequest request, CancellationToken cancellationToken)
    {
        return change.ChangeAsync(request.Id, request.CopyId, withdrawn: true, cancellationToken);
    }
}
