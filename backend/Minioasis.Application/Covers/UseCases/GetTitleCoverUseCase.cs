using Minioasis.Application.Covers.Errors;
using Minioasis.Application.Covers.Requests;
using Minioasis.Application.Covers.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Images;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Covers.UseCases;

/// <summary>
/// Gets one image of a title's cover photo, with its bytes unchanged (brief 012, <c>getTitleCoverStandard</c> and
/// <c>getTitleCoverThumbnail</c>).
/// </summary>
public sealed class GetTitleCoverUseCase(IImageStorageGateway<TitleId> gateway) : IUseCase<GetTitleCoverRequest, TitleCoverImageResponse>
{
    /// <summary>The operation name that the log carries with every failure of this use case.</summary>
    public const string Operation = "covers.get";

    public async Task<ApplicationResult<TitleCoverImageResponse>> ExecuteAsync(
        GetTitleCoverRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!TitleId.TryCreate(request.Id, out var titleId))
        {
            return Failure(CoverErrorDefinitions.InvalidIdentifier, CoverFailures.NoMetadata);
        }

        var result = await gateway.ReadAsync(titleId, request.Size, cancellationToken);
        if (result.IsFound)
        {
            return ApplicationResult<TitleCoverImageResponse>.Success(new TitleCoverImageResponse(result.Content));
        }

        var definition = CoverFailures.For(result.Outcome);
        return Failure(
            definition,
            definition == CoverErrorDefinitions.NotFound
                ? new Dictionary<string, string> { ["id"] = titleId.ToString() }
                : CoverFailures.NoMetadata);
    }

    private static ApplicationResult<TitleCoverImageResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<TitleCoverImageResponse>.Failure(new ApplicationError(definition, Operation, metadata));
}
