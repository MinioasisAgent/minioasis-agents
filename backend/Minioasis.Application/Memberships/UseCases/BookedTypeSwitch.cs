using Minioasis.Application.Memberships.Abstractions;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Memberships.Outcomes;
using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Memberships.UseCases;

/// <summary>
/// Switches a patron to the booked patron type once its day has come (brief 029, rule 9, and decision 3): writes the
/// booked category, then removes the booking. The gateway logs a write that fails, and the next read of the patron
/// tries again.
/// </summary>
internal sealed class BookedTypeSwitch(IMembershipGateway memberships)
{
    /// <summary>
    /// Reads the membership and, when its booking starts on <paramref name="today"/> or earlier, makes the two writes;
    /// the second only after the first succeeded. Returns whether it sent a write. Cancellation by the caller is thrown
    /// as <see cref="OperationCanceledException"/>.
    /// </summary>
    public async Task<bool> SwitchAsync(PatronId patronId, DateOnly today, CancellationToken cancellationToken)
    {
        var read = await memberships.ReadMembershipAsync(patronId, cancellationToken);
        if (!read.IsDone || read.Value.Booking is not { } booking || booking.From > today)
        {
            return false;
        }

        var update = new MembershipUpdate(booking.PatronTypeId, ExpiryDate: null, DateRenewed: null);
        if (await memberships.UpdateMembershipAsync(patronId, read.Value, update, cancellationToken) == MembershipGatewayOutcome.Done)
        {
            await memberships.RemoveAttributeAsync(patronId, booking.Id, cancellationToken);
        }

        return true;
    }
}
