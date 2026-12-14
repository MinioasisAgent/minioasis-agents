using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// Undoes the deferral of a charge (brief 030, rule 5, and decision 5): deletes every attribute <c>DEFERRED</c> with the
/// charge number, and stops at the first deletion that fails. The charge is read by
/// <see cref="DeferralChargeReader"/>. Nothing changes what the patron owes.
/// </summary>
public sealed class UndeferChargeUseCase(
    DeferralChargeReader reader,
    IPatronMarkGateway marks) : IUseCase<ChargeDeferralRequest, FinesRecordedResponse>
{
    /// <summary>
    /// The contract answers only <c>fines.not_deferred</c> when nothing can be undone. A settled charge is never deferred
    /// (rule 5), so its leftover attributes are left alone.
    /// </summary>
    public async Task<ApplicationResult<FinesRecordedResponse>> ExecuteAsync(
        ChargeDeferralRequest request,
        CancellationToken cancellationToken)
    {
        const string operation = FineOperationNames.Undefer;
        var (target, error) = await reader.ReadAsync(request, operation, cancellationToken);
        if (error is not null)
        {
            return error;
        }

        var (patronId, _, patron, charge) = target!;
        if (!FinesRules.IsDeferred(patron, charge.Id, charge.Owed))
        {
            return FinesFailure.Of<FinesRecordedResponse>(FineErrorDefinitions.NotDeferred, operation);
        }

        foreach (var deferral in (patron.Deferrals ?? []).Where(deferral => deferral.ChargeId == charge.Id))
        {
            var removed = await marks.RemoveDeferralAsync(patronId, deferral, cancellationToken);
            if (removed != PatronMarkOutcome.Done)
            {
                return DeferralChargeReader.Answer(removed, patronId, operation);
            }
        }

        return DeferralChargeReader.Answer(PatronMarkOutcome.Done, patronId, operation);
    }
}
