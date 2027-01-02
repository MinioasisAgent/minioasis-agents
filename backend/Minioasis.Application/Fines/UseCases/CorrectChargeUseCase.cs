using Minioasis.Application.Deposits.Errors;
using Minioasis.Application.Deposits.UseCases;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// Corrects a wrong deposit entry with an opposite entry, and the wrong entry stays (brief 061, rules 1 to 4). An unpaid
/// <c>DEPOSIT</c> charge gets a <c>FROM_DEPOSIT</c> credit, and a <c>DEPOSIT_OUT</c>, <c>DONATION</c>, or
/// <c>DEPOSIT_KEPT</c> charge that waits for its credit gets its reversing credit. When such a charge is settled, a
/// <c>DEPOSIT</c> charge of its amount comes first, and the reversing credit names that charge, so that the deposit held
/// rises. The deposit entries are read immediately before the first write. After a write fails, no further write is
/// made, and <c>finishDeposit</c> adds a missing credit (rule 5). The patron is not told (rule 6).
/// </summary>
public sealed class CorrectChargeUseCase(
    FinesPatronReader patrons,
    IPatronAccountGateway accounts,
    DepositReader deposits) : IUseCase<CorrectChargeRequest, FinesRecordedResponse>
{
    public async Task<ApplicationResult<FinesRecordedResponse>> ExecuteAsync(
        CorrectChargeRequest request,
        CancellationToken cancellationToken)
    {
        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier);
        }

        if (!ChargeId.TryCreate(request.ChargeId, out var chargeId))
        {
            return Failure(FineErrorDefinitions.InvalidIdentifier);
        }

        if (FinesRules.TypedReason(request.Reason) is not { } reason)
        {
            return Failure(RequestErrorDefinitions.InvalidRequest);
        }

        var (patron, patronError) = await patrons.ReadAsync(patronId, cancellationToken);
        if (patronError is not null)
        {
            return Failure(patronError, patronId);
        }

        if (await accounts.ReadChargeAsync(patronId, chargeId, cancellationToken) is not { } found)
        {
            return Failure(FineErrorDefinitions.ChargeNotFound);
        }

        var account = await accounts.ReadAccountAsync(patronId, cancellationToken);
        var unappliedCredit = FinesRules.Round(account.UnappliedCredit);
        if (unappliedCredit > 0m)
        {
            return Failure(FineErrorDefinitions.UnappliedCredit, amount: FinesRules.Format(unappliedCredit));
        }

        // The last read before the write decides. Every charge that can be corrected is among these entries.
        var deposit = await deposits.ReadAsync(patronId, cancellationToken);
        var charge = deposit.Charge(chargeId.Value) ?? found;
        var terminated = patron!.Termination is not null;
        var leavesDeposit = FinesRules.LeavesDeposit(charge.DebitType);
        var waits = leavesDeposit && FinesRules.Round(charge.Owed) > 0m;
        if (!waits && deposit.IsUnfinished(terminated))
        {
            return Failure(DepositErrorDefinitions.Unfinished);
        }

        var needsTwoWrites = leavesDeposit && !waits;
        if (needsTwoWrites && deposit.Unpaid > 0m)
        {
            return Failure(DepositErrorDefinitions.Unpaid);
        }

        if (!CorrectionRules.IsCorrectable(charge, deposit, terminated))
        {
            return Failure(FineErrorDefinitions.NotCorrectable);
        }

        var note = CorrectionNote.For(charge.Id, reason);
        var creditType = CorrectionRules.ReversalOf(charge.DebitType) ?? CreditTypes.FromDeposit;
        var creditedCharge = needsTwoWrites
            ? await accounts.AddChargeAsync(patronId, DebitTypes.Deposit, charge.Amount, note, cancellationToken)
            : charge.Id;
        await accounts.CreditChargeAsync(patronId, creditType, charge.Amount, creditedCharge, note, cancellationToken);
        return ApplicationResult<FinesRecordedResponse>.Success(new FinesRecordedResponse(patronId.ToString()));
    }

    private static ApplicationResult<FinesRecordedResponse> Failure(
        ApplicationErrorDefinition definition,
        PatronId? patronId = null,
        string? amount = null) =>
        FinesFailure.Of<FinesRecordedResponse>(definition, patronId, amount);
}
