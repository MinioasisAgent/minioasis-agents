using Minioasis.Application.Memberships.UseCases;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Patrons.UseCases;

/// <summary>
/// Gets one patron's record by the patron's Koha number. When a booked patron type starts today or earlier, it first
/// switches the patron to that type and then reads the record again (brief 029, rule 9); when the switch or the second
/// read fails, it answers with the record that it read first. Then it reads the deposit of the patron's type and the
/// patron's balance, and adds the patron's status (brief 030, rule 2); when one of these reads fails, nothing is
/// returned in part.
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

        var found = await gateway.GetPatronAsync(patronId, cancellationToken);
        if (found is null)
        {
            return Failure(PatronErrorDefinitions.NotFound, new Dictionary<string, string> { ["id"] = patronId.ToString() });
        }

        var patron = await SwitchBookedTypeAsync(patronId, found, cancellationToken);
        var status = await standing.ReadStatusAsync(patronId, patron, cancellationToken);
        return ApplicationResult<GetPatronResponse>.Success(patron with
        {
            Status = status
        });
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

        try
        {
            return await gateway.GetPatronAsync(patronId, cancellationToken) ?? patron;
        }
        catch (KohaFailedException)
        {
            // Rule 9: when the second read fails, the answer is the record that was read first.
            return patron;
        }
    }

    private static ApplicationResult<GetPatronResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<GetPatronResponse>.Failure(new ApplicationError(definition, PatronOperationNames.Get, metadata));
}
