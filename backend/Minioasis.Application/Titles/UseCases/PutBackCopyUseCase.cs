using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// Puts a withdrawn copy back into use (brief 055, <c>putBackCopy</c>). The steps are <see cref="CopyWithdrawnStatusChange"/>, which
/// withdrawing a copy shares.
/// </summary>
public sealed class PutBackCopyUseCase(CopyWithdrawnStatusChange change) : IUseCase<PutBackCopyRequest, CopyChangedResponse>
{
    public Task<ApplicationResult<CopyChangedResponse>> ExecuteAsync(PutBackCopyRequest request, CancellationToken cancellationToken)
    {
        return change.ChangeAsync(request.Id, request.CopyId, withdrawn: false, cancellationToken);
    }
}
