using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Patrons.UseCases;

/// <summary>
/// Gets one patron's record by the patron's Koha number.
/// </summary>
internal sealed class GetPatronUseCase(IGetPatronGateway gateway) : IGetPatronUseCase
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<GetPatronResponse>> ExecuteAsync(
        GetPatronRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!PatronId.TryCreate(request.Id, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier, NoMetadata);
        }

        var result = await gateway.GetPatronAsync(patronId, cancellationToken);
        if (result.IsFound)
        {
            return ApplicationResult<GetPatronResponse>.Success(result.Patron);
        }

        return result.Outcome switch
        {
            GetPatronOutcome.NotFound => Failure(
                PatronErrorDefinitions.NotFound,
                new Dictionary<string, string> { ["id"] = patronId.ToString() }),
            GetPatronOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed, NoMetadata),
            GetPatronOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse, NoMetadata),
            GetPatronOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable, NoMetadata),
            _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {result.Outcome}."),
        };
    }

    private static ApplicationResult<GetPatronResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<GetPatronResponse>.Failure(new ApplicationError(definition, PatronOperationNames.Get, metadata));
}
