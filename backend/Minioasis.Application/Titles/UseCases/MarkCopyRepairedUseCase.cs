using Minioasis.Application.Items.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// Marks a damaged copy as repaired (brief 044, <c>markCopyRepaired</c>). It checks both numbers as marking a copy found
/// does (brief 031), reads whether the copy is damaged, writes nothing when it is not (rule 5), and otherwise clears the
/// mark one time and never again. A copy on loan is cleared too (rule 6).
/// </summary>
public sealed class MarkCopyRepairedUseCase(ICopyDamagedGateway copies) : IUseCase<MarkCopyRepairedRequest, CopyChangedResponse>
{
    public async Task<ApplicationResult<CopyChangedResponse>> ExecuteAsync(MarkCopyRepairedRequest request, CancellationToken cancellationToken)
    {
        if (!TitleId.TryCreate(request.Id, out var titleId))
        {
            return Failure(TitleErrorDefinitions.InvalidIdentifier, TitleRules.NoMetadata);
        }

        if (!ItemId.TryCreate(request.CopyId, out var copyId))
        {
            return Failure(TitleErrorDefinitions.InvalidCopyIdentifier, TitleRules.NoMetadata);
        }

        var damaged = await copies.IsCopyDamagedAsync(titleId, copyId, cancellationToken);
        if (damaged is null)
        {
            return Failure(TitleErrorDefinitions.CopyNotFound, TitleRules.CopyIdentifierMetadata(copyId));
        }

        if (damaged == false)
        {
            return Changed(copyId);
        }

        return await copies.ClearCopyDamagedAsync(titleId, copyId, cancellationToken)
            ? Changed(copyId)
            : Failure(TitleErrorDefinitions.CopyNotFound, TitleRules.CopyIdentifierMetadata(copyId));
    }

    private static ApplicationResult<CopyChangedResponse> Changed(ItemId copyId) =>
        ApplicationResult<CopyChangedResponse>.Success(new CopyChangedResponse(copyId.ToString()));

    private static ApplicationResult<CopyChangedResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<CopyChangedResponse>.Failure(new ApplicationError(definition, metadata));
}
