using Minioasis.Application.Memberships.Abstractions;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Memberships.UseCases;

/// <summary>
/// Switches a patron to the booked patron type once its day has come (brief 029, rule 9, and decision 3): writes the
/// booked category, then removes the booking. A failure of Koha in any of these steps does not fail the read of the
/// patron: the gateway logs it, and the next read of the patron tries again.
/// </summary>
public sealed class BookedTypeSwitch(IMembershipGateway memberships)
{
    /// <summary>
    /// Reads the membership and, when its booking starts on <paramref name="today"/> or earlier, makes the two writes;
    /// the second only after the first succeeded. Returns whether it sent a write. Cancellation by the caller is thrown
    /// as <see cref="OperationCanceledException"/>.
    /// </summary>
    internal async Task<bool> SwitchAsync(PatronId patronId, DateOnly today, CancellationToken cancellationToken)
    {
        StoredMembership? read;
        try
        {
            read = await memberships.ReadMembershipAsync(patronId, cancellationToken);
        }
        catch (KohaFailedException)
        {
            return false;
        }

        if (read?.Booking is not { } booking || booking.From > today)
        {
            return false;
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

        return true;
    }
}
