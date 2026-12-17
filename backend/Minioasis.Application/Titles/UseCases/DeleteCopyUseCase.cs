using Minioasis.Application.Items.Abstractions;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// Removes a copy of a title (brief 014, <c>deleteCopy</c>): checks both numbers, reads the copy to confirm that it
/// belongs to the title, and then asks the library system once to delete it. The library system decides whether the
/// copy may be removed (rule 6).
/// </summary>
public sealed class DeleteCopyUseCase(IGetItemGateway items, IDeleteCopyGateway copies) : IUseCase<DeleteCopyRequest, CopyChangedResponse>
{
    public async Task<ApplicationResult<CopyChangedResponse>> ExecuteAsync(
        DeleteCopyRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!TitleId.TryCreate(request.Id, out var titleId))
        {
            return Failure(TitleErrorDefinitions.InvalidIdentifier, TitleRules.NoMetadata);
        }

        if (!ItemId.TryCreate(request.CopyId, out var copyId))
        {
            return Failure(TitleErrorDefinitions.InvalidCopyIdentifier, TitleRules.NoMetadata);
        }

        var found = await items.GetItemAsync(copyId, cancellationToken);
        if (found?.BibliographicRecordId != titleId.ToString())
        {
            return Failure(TitleErrorDefinitions.CopyNotFound, TitleRules.CopyIdentifierMetadata(copyId));
        }

        var deleted = await copies.DeleteCopyAsync(copyId, cancellationToken);
        return deleted switch
        {
            DeleteCopyOutcome.Deleted => ApplicationResult<CopyChangedResponse>.Success(new CopyChangedResponse(copyId.ToString())),
            DeleteCopyOutcome.OnLoan => Failure(TitleErrorDefinitions.CopyOnLoan, TitleRules.NoMetadata),
            DeleteCopyOutcome.Reserved => Failure(TitleErrorDefinitions.CopyReserved, TitleRules.NoMetadata),
            DeleteCopyOutcome.Refused => Failure(TitleErrorDefinitions.CopyNotRemoved, TitleRules.NoMetadata),
            _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {deleted}."),
        };
    }

    private static ApplicationResult<CopyChangedResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<CopyChangedResponse>.Failure(new ApplicationError(definition, TitleOperationNames.DeleteCopy, metadata));
}
