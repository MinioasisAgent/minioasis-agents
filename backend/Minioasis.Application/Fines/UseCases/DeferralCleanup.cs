using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// Deletes the deferrals of the charges that a payment or a waiver settled, after Koha has settled them (brief 030,
/// rule 5). A deletion that fails is logged by the gateway, and the remaining deletions are still
/// sent; it changes neither the answer nor what staff see, because a
/// deferral of a settled charge is ignored.
/// </summary>
public sealed class DeferralCleanup(IPatronMarkGateway marks)
{
    internal async Task RemoveAsync(
        PatronId patronId,
        GetPatronResponse patron,
        IEnumerable<int> settledChargeIds,
        CancellationToken cancellationToken)
    {
        var settled = settledChargeIds.ToHashSet();
        foreach (var deferral in (patron.Deferrals ?? []).Where(deferral => settled.Contains(deferral.ChargeId)))
        {
            try
            {
                await marks.RemoveDeferralAsync(patronId, deferral, cancellationToken);
            }
            catch (KohaFailedException)
            {
                // The gateway has logged the failure. The deferral of a settled charge is ignored, so the next
                // deferral is still deleted.
            }
        }
    }
}
