using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// Defers a charge (brief 030, rule 5, and decision 5): adds one attribute <c>DEFERRED</c> with the charge number. The
/// charge is read by <see cref="DeferralChargeReader"/>. Nothing changes what the patron owes.
/// </summary>
public sealed class DeferChargeUseCase(
    DeferralChargeReader reader,
    IPatronMarkGateway marks) : IUseCase<ChargeDeferralRequest, FinesRecordedResponse>
{
    public async Task<ApplicationResult<FinesRecordedResponse>> ExecuteAsync(
        ChargeDeferralRequest request,
        CancellationToken cancellationToken)
    {
        const string operation = FineOperationNames.Defer;
        var (target, error) = await reader.ReadAsync(request, operation, cancellationToken);
        if (error is not null)
        {
            return error;
        }

        var (patronId, chargeId, patron, charge) = target!;
        if (FinesRules.Round(charge.Owed) <= 0m)
        {
            return FinesFailure.Of<FinesRecordedResponse>(FineErrorDefinitions.AlreadySettled, operation);
        }

        if (FinesRules.IsDeferred(patron, charge.Id, charge.Owed))
        {
            return FinesFailure.Of<FinesRecordedResponse>(FineErrorDefinitions.AlreadyDeferred, operation);
        }

        await marks.AddDeferralAsync(patronId, chargeId, cancellationToken);
        return ApplicationResult<FinesRecordedResponse>.Success(new FinesRecordedResponse(patronId.ToString()));
    }
}
