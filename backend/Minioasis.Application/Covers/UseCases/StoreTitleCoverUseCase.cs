using Minioasis.Application.Covers.Errors;
using Minioasis.Application.Covers.Models;
using Minioasis.Application.Covers.Requests;
using Minioasis.Application.Covers.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Files;
using Minioasis.Application.Shared.Images;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Covers.UseCases;

/// <summary>
/// Stores or replaces the cover photo of a title (brief 012, <c>putTitleCover</c>).
/// </summary>
/// <remarks>
/// Both images are checked before the first storage call, so an invalid part stores nothing (rule 2). The standard
/// image is stored first, then the thumbnail. If the second call fails, the standard image is already replaced, and
/// sending the request again completes the change (rule 6).
/// </remarks>
public sealed class StoreTitleCoverUseCase(IImageStorageGateway<TitleId> gateway) : IUseCase<StoreTitleCoverRequest, TitleCoverChangedResponse>
{
    /// <summary>The operation name that the log carries with every failure of this use case.</summary>
    public const string Operation = "covers.store";

    public async Task<ApplicationResult<TitleCoverChangedResponse>> ExecuteAsync(
        StoreTitleCoverRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!TitleId.TryCreate(request.Id, out var titleId))
        {
            return Failure(CoverErrorDefinitions.InvalidIdentifier);
        }

        if (request.Standard is null || request.Thumbnail is null)
        {
            return Failure(CoverErrorDefinitions.InvalidRequest);
        }

        if (!CoverImage.TryCreate(ImageSize.Standard, request.Standard, out var standard)
            || !CoverImage.TryCreate(ImageSize.Thumbnail, request.Thumbnail, out var thumbnail))
        {
            return Failure(CoverErrorDefinitions.InvalidPhoto);
        }

        foreach (var image in new[] { standard, thumbnail })
        {
            var outcome = await gateway.StoreAsync(titleId, image.Size, image.Content, cancellationToken);
            if (outcome != FileWriteOutcome.Succeeded)
            {
                return Failure(CoverFailures.For(outcome));
            }
        }

        return ApplicationResult<TitleCoverChangedResponse>.Success(new TitleCoverChangedResponse(titleId.ToString()));
    }

    private static ApplicationResult<TitleCoverChangedResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<TitleCoverChangedResponse>.Failure(
            new ApplicationError(definition, Operation, CoverFailures.NoMetadata));
}
