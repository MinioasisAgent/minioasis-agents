using Minioasis.Application.Covers.Abstractions;
using Minioasis.Application.Covers.Errors;
using Minioasis.Application.Covers.Models;
using Minioasis.Application.Covers.Outcomes;
using Minioasis.Application.Covers.Requests;
using Minioasis.Application.Covers.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Covers.UseCases;

/// <summary>
/// Removes the cover photo of a title: both images (brief 012, <c>deleteTitleCover</c>).
/// </summary>
/// <remarks>
/// A title without a cover, or a storage without the bucket, also ends in success (rule 4). The standard image is
/// deleted first, then the thumbnail. If the second call fails, sending the request again completes the change
/// (rule 6).
/// </remarks>
public sealed class DeleteTitleCoverUseCase(ICoverStorageGateway gateway) : IUseCase<DeleteTitleCoverRequest, TitleCoverChangedResponse>
{
    /// <summary>The operation name that the log carries with every failure of this use case.</summary>
    public const string Operation = "covers.delete";

    public async Task<ApplicationResult<TitleCoverChangedResponse>> ExecuteAsync(
        DeleteTitleCoverRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!TitleId.TryCreate(request.Id, out var titleId))
        {
            return Failure(CoverErrorDefinitions.InvalidIdentifier);
        }

        foreach (var size in new[] { CoverSize.Standard, CoverSize.Thumbnail })
        {
            var outcome = await gateway.DeleteAsync(titleId, size, cancellationToken);
            if (outcome != CoverWriteOutcome.Succeeded)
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
