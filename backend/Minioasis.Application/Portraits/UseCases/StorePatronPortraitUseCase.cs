using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Portraits.Errors;
using Minioasis.Application.Portraits.Models;
using Minioasis.Application.Portraits.Requests;
using Minioasis.Application.Portraits.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Files;
using Minioasis.Application.Shared.Images;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Portraits.UseCases;

/// <summary>
/// Stores or replaces the portrait of a patron (brief 018, <c>putPatronPortrait</c>). It does not call Koha and does
/// not check that the patron exists (decision 6).
/// </summary>
/// <remarks>
/// Both images are checked before the first storage call, so an invalid part stores nothing (rule 2). The standard
/// image is stored first, then the thumbnail. If the second call fails, the standard image is already replaced, and
/// sending the request again completes the change (rule 4).
/// </remarks>
public sealed class StorePatronPortraitUseCase(IImageStorageGateway<PatronId> gateway) : IUseCase<StorePatronPortraitRequest, PatronPortraitChangedResponse>
{
    /// <summary>The operation name that the log carries with every failure of this use case.</summary>
    public const string Operation = "portraits.store";

    public async Task<ApplicationResult<PatronPortraitChangedResponse>> ExecuteAsync(
        StorePatronPortraitRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!PatronId.TryCreate(request.Id, out var patronId))
        {
            return Failure(PortraitErrorDefinitions.InvalidIdentifier);
        }

        if (request.Standard is null || request.Thumbnail is null)
        {
            return Failure(PortraitErrorDefinitions.InvalidRequest);
        }

        if (!PortraitImage.TryCreate(ImageSize.Standard, request.Standard, out var standard)
            || !PortraitImage.TryCreate(ImageSize.Thumbnail, request.Thumbnail, out var thumbnail))
        {
            return Failure(PortraitErrorDefinitions.InvalidPhoto);
        }

        foreach (var image in new[] { standard, thumbnail })
        {
            var outcome = await gateway.StoreAsync(patronId, image.Size, image.Content, cancellationToken);
            if (outcome != FileWriteOutcome.Succeeded)
            {
                return Failure(PortraitFailures.For(outcome));
            }
        }

        return ApplicationResult<PatronPortraitChangedResponse>.Success(
            new PatronPortraitChangedResponse(patronId.ToString()));
    }

    private static ApplicationResult<PatronPortraitChangedResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<PatronPortraitChangedResponse>.Failure(
            new ApplicationError(definition, Operation, PortraitFailures.NoMetadata));
}
