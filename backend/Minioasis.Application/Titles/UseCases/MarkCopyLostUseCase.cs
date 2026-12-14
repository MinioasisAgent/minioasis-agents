using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// Marks a copy as lost (brief 031, <c>markCopyLost</c>). The steps are <see cref="CopyLostStatusChange"/>, which
/// marking a copy as found shares.
/// </summary>
public sealed class MarkCopyLostUseCase(CopyLostStatusChange change) : IUseCase<MarkCopyLostRequest, CopyChangedResponse>
{
    public Task<ApplicationResult<CopyChangedResponse>> ExecuteAsync(MarkCopyLostRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return change.ChangeAsync(request.Id, request.CopyId, lost: true, TitleOperationNames.MarkCopyLost, cancellationToken);
    }
}
