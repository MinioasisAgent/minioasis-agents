using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Files;
using Minioasis.Application.Shared.Images;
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
/// Removes a title that has no copies (brief 014, <c>deleteTitle</c>): asks the library system once to delete it, and
/// then deletes its cover photo, as brief 012, rule 4, deletes one (rule 7).
/// </summary>
public sealed class DeleteTitleUseCase(IDeleteTitleGateway titles, IImageStorageGateway<TitleId> covers) : IUseCase<DeleteTitleRequest, TitleChangedResponse>
{
    public async Task<ApplicationResult<TitleChangedResponse>> ExecuteAsync(
        DeleteTitleRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!TitleId.TryCreate(request.Id, out var titleId))
        {
            return Failure(TitleErrorDefinitions.InvalidIdentifier, TitleRules.NoMetadata);
        }

        var deleted = await titles.DeleteTitleAsync(titleId, cancellationToken);
        if (deleted != DeleteTitleOutcome.Deleted)
        {
            return deleted switch
            {
                DeleteTitleOutcome.NotFound => Failure(TitleErrorDefinitions.NotFound, TitleRules.IdentifierMetadata(titleId)),
                DeleteTitleOutcome.HasCopies => Failure(TitleErrorDefinitions.HasCopies, TitleRules.NoMetadata),
                DeleteTitleOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed, TitleRules.NoMetadata),
                DeleteTitleOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse, TitleRules.NoMetadata),
                DeleteTitleOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable, TitleRules.NoMetadata),
                _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {deleted}."),
            };
        }

        // The title is gone, so a cover that stays behind is only unused (brief 012, decision 7). A failure of the
        // storage therefore does not change the response. The storage gateway logs it, and the thumbnail is not tried
        // after the standard image failed.
        foreach (var size in new[] { ImageSize.Standard, ImageSize.Thumbnail })
        {
            if (await covers.DeleteAsync(titleId, size, cancellationToken) != FileWriteOutcome.Succeeded)
            {
                break;
            }
        }

        return ApplicationResult<TitleChangedResponse>.Success(new TitleChangedResponse(titleId.ToString()));
    }

    private static ApplicationResult<TitleChangedResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<TitleChangedResponse>.Failure(new ApplicationError(definition, TitleOperationNames.Delete, metadata));
}
