using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Portraits.Abstractions;
using Minioasis.Application.Portraits.Errors;
using Minioasis.Application.Portraits.Requests;
using Minioasis.Application.Portraits.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Portraits.UseCases;

/// <summary>
/// Gets one image of a patron's portrait, with its bytes unchanged (brief 018, <c>getPatronPortraitStandard</c> and
/// <c>getPatronPortraitThumbnail</c>).
/// </summary>
public sealed class GetPatronPortraitUseCase(IPortraitStorageGateway gateway) : IUseCase<GetPatronPortraitRequest, PatronPortraitImageResponse>
{
    /// <summary>The operation name that the log carries with every failure of this use case.</summary>
    public const string Operation = "portraits.get";

    public async Task<ApplicationResult<PatronPortraitImageResponse>> ExecuteAsync(
        GetPatronPortraitRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!PatronId.TryCreate(request.Id, out var patronId))
        {
            return Failure(PortraitErrorDefinitions.InvalidIdentifier, PortraitFailures.NoMetadata);
        }

        var result = await gateway.ReadAsync(patronId, request.Size, cancellationToken);
        if (result.IsFound)
        {
            return ApplicationResult<PatronPortraitImageResponse>.Success(
                new PatronPortraitImageResponse(result.Content));
        }

        var definition = PortraitFailures.For(result.Outcome);
        return Failure(
            definition,
            definition == PortraitErrorDefinitions.NotFound
                ? new Dictionary<string, string> { ["id"] = patronId.ToString() }
                : PortraitFailures.NoMetadata);
    }

    private static ApplicationResult<PatronPortraitImageResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<PatronPortraitImageResponse>.Failure(new ApplicationError(definition, Operation, metadata));
}
