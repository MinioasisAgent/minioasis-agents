using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Portraits.Abstractions;
using Minioasis.Application.Portraits.Errors;
using Minioasis.Application.Portraits.Models;
using Minioasis.Application.Portraits.Outcomes;
using Minioasis.Application.Portraits.Requests;
using Minioasis.Application.Portraits.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Portraits.UseCases;

/// <summary>
/// Removes the portrait of a patron: both images (brief 018, <c>deletePatronPortrait</c>).
/// </summary>
/// <remarks>
/// A patron without a portrait, or a storage without the bucket, also ends in success (rule 4, as brief 012, rule 4,
/// says for covers). The standard image is deleted first, then the thumbnail. If the second call fails, sending the
/// request again completes the change.
/// </remarks>
public sealed class DeletePatronPortraitUseCase(IPortraitStorageGateway gateway) : IUseCase<DeletePatronPortraitRequest, PatronPortraitChangedResponse>
{
    /// <summary>The operation name that the log carries with every failure of this use case.</summary>
    public const string Operation = "portraits.delete";

    public async Task<ApplicationResult<PatronPortraitChangedResponse>> ExecuteAsync(
        DeletePatronPortraitRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!PatronId.TryCreate(request.Id, out var patronId))
        {
            return Failure(PortraitErrorDefinitions.InvalidIdentifier);
        }

        foreach (var size in new[] { PortraitSize.Standard, PortraitSize.Thumbnail })
        {
            var outcome = await gateway.DeleteAsync(patronId, size, cancellationToken);
            if (outcome != PortraitWriteOutcome.Succeeded)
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
