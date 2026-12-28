using Minioasis.Application.Memberships.Abstractions;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Memberships.UseCases;

/// <summary>
/// Saves the fee that a patron paid, after the last write of an upgrade or a renewal (brief 029, rule 11).
/// </summary>
public sealed class PaidFeeSaving(IMembershipGateway memberships)
{
    /// <summary>
    /// Deletes the entry that <paramref name="membership"/> holds, if any, and then adds <paramref name="paidFee"/>. A
    /// failure of Koha does not fail the action, because the charge, the change, and the payment are complete (part 5):
    /// the gateway logs it, and the entry stays missing or unchanged.
    /// </summary>
    internal async Task SaveAsync(
        PatronId patronId,
        StoredMembership membership,
        PaidFee paidFee,
        CancellationToken cancellationToken)
    {
        try
        {
            if (membership.PaidFee is { } stored)
            {
                await memberships.RemoveAttributeAsync(patronId, stored.Id, cancellationToken);
            }

            await memberships.AddPaidFeeAsync(patronId, paidFee, cancellationToken);
        }
        catch (KohaFailedException)
        {
            // The gateway has logged the failure, and the next upgrade falls back as decision 8 says.
        }
    }
}
