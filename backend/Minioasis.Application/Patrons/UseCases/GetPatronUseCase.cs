using Minioasis.Application.Memberships.UseCases;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Patrons.UseCases;

/// <summary>
/// Gets one patron's record by the patron's Koha number. When a booked patron type starts today or earlier, it first
/// switches the patron to that type and then reads the record again (brief 029, rule 9); when the switch or the second
/// read fails, it answers with the record that it read first. Then it reads the deposit of the patron's type, the
/// patron's balance, and the fine so far of the late books, and adds the patron's status (brief 036, rule 2); when one
/// of these reads fails, nothing is returned in part (brief 036, step 6).
/// </summary>
public sealed class GetPatronUseCase(
    IGetPatronGateway gateway,
    BookedTypeSwitch bookedTypes,
    PatronStanding standing,
    LibraryCalendar calendar) : IUseCase<GetPatronRequest, GetPatronResponse>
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
            var patron = await SwitchBookedTypeAsync(patronId, result.Patron, cancellationToken);
            var (status, error, metadata) = await standing.ReadStatusAsync(patronId, patron, cancellationToken);
            return error is null
                ? ApplicationResult<GetPatronResponse>.Success(patron with
                {
                    Status = status
                })
                : Failure(error, metadata);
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

    private async Task<GetPatronResponse> SwitchBookedTypeAsync(
        PatronId patronId,
        GetPatronResponse patron,
        CancellationToken cancellationToken)
    {
        var today = calendar.Today();
        if (patron.NextPatronTypeFrom is not { } from || from > today || !await bookedTypes.SwitchAsync(patronId, today, cancellationToken))
        {
            return patron;
        }

        var reread = await gateway.GetPatronAsync(patronId, cancellationToken);
        return reread.IsFound ? reread.Patron : patron;
    }

    private static ApplicationResult<GetPatronResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<GetPatronResponse>.Failure(new ApplicationError(definition, PatronOperationNames.Get, metadata));
}
