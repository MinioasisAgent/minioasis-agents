using Minioasis.Application.Memberships.Abstractions;
using Minioasis.Application.Memberships.Models;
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
    IMembershipGateway memberships,
    PatronStanding standing,
    LibraryCalendar calendar) : IUseCase<GetPatronRequest, GetPatronResponse>
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<GetPatronResponse>> ExecuteAsync(
        GetPatronRequest request,
        CancellationToken cancellationToken)
    {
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

    /// <summary>
    /// Switches the patron to the booked patron type once its day has come (brief 029, rule 9, and decision 3): reads the
    /// membership and, when its booking starts today or earlier, writes the booked category and then removes the
    /// booking, the second only after the first succeeded. A failure of Koha in any of these steps does not fail the read
    /// of the patron: the gateway logs it, and the next read of the patron tries again. After a write, the record is read
    /// again; when that read fails, the answer is the record that was read first.
    /// </summary>
    private async Task<GetPatronResponse> SwitchBookedTypeAsync(
        PatronId patronId,
        GetPatronResponse patron,
        CancellationToken cancellationToken)
    {
        var today = calendar.Today();
        if (patron.NextPatronTypeFrom is not { } from || from > today)
        {
            return patron;
        }

        StoredMembership? read;
        try
        {
            read = await memberships.ReadMembershipAsync(patronId, cancellationToken);
        }
        catch (KohaFailedException)
        {
            return patron;
        }

        if (read?.Booking is not { } booking || booking.From > today)
        {
            return patron;
        }

        try
        {
            var update = new MembershipUpdate(booking.PatronTypeId, ExpiryDate: null, DateRenewed: null);
            await memberships.UpdateMembershipAsync(patronId, read, update, cancellationToken);
            await memberships.RemoveAttributeAsync(patronId, booking.Id, cancellationToken);
        }
        catch (KohaFailedException)
        {
            // The gateway has logged the failure, and the next read of the patron tries again.
        }

        try
        {
            return await gateway.GetPatronAsync(patronId, cancellationToken) ?? patron;
        }
        catch (KohaFailedException)
        {
            return patron;
        }
    }

    private static ApplicationResult<GetPatronResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<GetPatronResponse>.Failure(new ApplicationError(definition, metadata));
}
