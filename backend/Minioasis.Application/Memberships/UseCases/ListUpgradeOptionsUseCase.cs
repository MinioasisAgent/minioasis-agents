using Minioasis.Application.Memberships.Errors;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Memberships.Requests;
using Minioasis.Application.Memberships.Responses;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Memberships.UseCases;

/// <summary>
/// Lists the possible upgrades of a patron's membership, each with every line of its calculation (brief 029, part 2,
/// steps 2 and 3, and rules 1 to 3). A terminated patron has none (brief 030, rule 9). Writes nothing.
/// </summary>
public sealed class ListUpgradeOptionsUseCase(MembershipReader reader, LibraryCalendar calendar) : IUseCase<MembershipOptionsRequest, UpgradeOptionsResponse>
{
    public async Task<ApplicationResult<UpgradeOptionsResponse>> ExecuteAsync(
        MembershipOptionsRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return MembershipFailure.Of<UpgradeOptionsResponse>(PatronErrorDefinitions.InvalidIdentifier, MembershipOperationNames.ListUpgradeOptions);
        }

        var (context, error) = await reader.ReadAsync(patronId, cancellationToken);
        if (error is not null)
        {
            return MembershipFailure.Of<UpgradeOptionsResponse>(error, MembershipOperationNames.ListUpgradeOptions, patronId);
        }

        var membership = context!.Membership;
        var today = calendar.Today();
        if (membership.IsTerminated)
        {
            return Unavailable(UpgradeUnavailableReason.Terminated, booking: null);
        }

        if (MembershipRules.IsExpired(membership.ExpiryDate, today))
        {
            return Unavailable(UpgradeUnavailableReason.Expired, booking: null);
        }

        if (membership.Booking is { } booking)
        {
            return Unavailable(UpgradeUnavailableReason.TypeBooked, booking);
        }

        // A type whose credit is larger than its fee is an upgrade by rule 1, but cannot be chosen.
        List<UpgradeOptionResponse> options =
        [
            .. context.PatronTypes
                .Where(type => MembershipRules.IsUpgrade(context.CurrentType, type))
                .Select(type => MembershipRules.Quote(context.CurrentType, type, membership.ExpiryDate, today))
                .Where(option => option.Amount >= 0m),
        ];
        return ApplicationResult<UpgradeOptionsResponse>.Success(new UpgradeOptionsResponse(null, null, null, options));
    }

    private static ApplicationResult<UpgradeOptionsResponse> Unavailable(UpgradeUnavailableReason reason, StoredBooking? booking) =>
        ApplicationResult<UpgradeOptionsResponse>.Success(
            new UpgradeOptionsResponse(reason, booking?.PatronTypeId, booking?.From, []));
}
