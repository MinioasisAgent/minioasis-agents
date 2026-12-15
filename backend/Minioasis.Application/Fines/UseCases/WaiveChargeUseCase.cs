using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Outcomes;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// Waives one whole charge (brief 022, rules 2, 3, and 5). The charge is read through the patron, so that a charge of
/// another patron is not found; then the account is read immediately before the write, and the waiver is sent only
/// when there is no unapplied credit, the charge still owes something, and it is not the fine of a book still on loan
/// (brief 037, rule 3), because Koha's nightly job would raise a waived growing fine again (brief 037, decision 3). So
/// a repeated press after a lost answer writes nothing (part 5). After Koha has recorded the waiver, the charge's deferrals are deleted (brief 030, rule 5).
/// </summary>
public sealed class WaiveChargeUseCase(
    FinesPatronReader patrons,
    IPatronAccountGateway accounts,
    DeferralCleanup deferrals) : IUseCase<WaiveChargeRequest, FinesRecordedResponse>
{
    public async Task<ApplicationResult<FinesRecordedResponse>> ExecuteAsync(
        WaiveChargeRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier);
        }

        if (!ChargeId.TryCreate(request.ChargeId, out var chargeId))
        {
            return Failure(FineErrorDefinitions.InvalidIdentifier);
        }

        var (patron, patronError) = await patrons.ReadAsync(patronId, cancellationToken);
        if (patronError is not null)
        {
            return Failure(patronError, patronId);
        }

        var charge = await accounts.ReadChargeAsync(patronId, chargeId, cancellationToken);
        if (!charge.IsRead)
        {
            return Failure(charge.Outcome == FinesGatewayOutcome.ChargeNotFound
                ? FineErrorDefinitions.ChargeNotFound
                : FinesRules.ErrorOf(charge.Outcome));
        }

        var account = await accounts.ReadAccountAsync(patronId, cancellationToken);
        if (!account.IsRead)
        {
            return Failure(FinesRules.ErrorOf(account.Outcome));
        }

        var unappliedCredit = FinesRules.Round(account.Value.UnappliedCredit);
        if (unappliedCredit > 0)
        {
            return Failure(FineErrorDefinitions.UnappliedCredit, amount: FinesRules.Format(unappliedCredit));
        }

        if (FinesRules.Round(charge.Value.Owed) <= 0)
        {
            return Failure(FineErrorDefinitions.AlreadySettled);
        }

        if (FinesRules.IsStillOnLoan(charge.Value.Status, charge.Value.CheckoutId))
        {
            return Failure(FineErrorDefinitions.BookNotReturned);
        }

        var outcome = await accounts.WaiveAsync(patronId, chargeId, charge.Value.Owed, cancellationToken);
        if (outcome != FinesGatewayOutcome.Done)
        {
            return Failure(FinesRules.ErrorOf(outcome));
        }

        await deferrals.RemoveAsync(patronId, patron!, [chargeId.Value], cancellationToken);
        return ApplicationResult<FinesRecordedResponse>.Success(new FinesRecordedResponse(patronId.ToString()));
    }

    private static ApplicationResult<FinesRecordedResponse> Failure(
        ApplicationErrorDefinition definition,
        PatronId? patronId = null,
        string? amount = null) =>
        FinesFailure.Of<FinesRecordedResponse>(definition, FineOperationNames.Waive, patronId, amount);
}
