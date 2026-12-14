using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// Marks a copy as found (brief 031, <c>markCopyFound</c>). The steps are <see cref="CopyLostStatusChange"/>, which
/// marking a copy as lost shares.
/// </summary>
public sealed class MarkCopyFoundUseCase(CopyLostStatusChange change) : IUseCase<MarkCopyFoundRequest, CopyChangedResponse>
{
    public Task<ApplicationResult<CopyChangedResponse>> ExecuteAsync(MarkCopyFoundRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return change.ChangeAsync(request.Id, request.CopyId, lost: false, TitleOperationNames.MarkCopyFound, cancellationToken);
    }
}
