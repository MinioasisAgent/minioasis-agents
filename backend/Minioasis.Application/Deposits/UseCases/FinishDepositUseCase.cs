using Minioasis.Application.Deposits.Errors;
using Minioasis.Application.Deposits.Requests;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Deposits.UseCases;

/// <summary>
/// Finishes a deposit movement or a correction that stopped half-way, and repeats only what is missing (brief 060, rule
/// 7; brief 061, rule 5). First, each <c>DEPOSIT</c> charge of a correction gets its credit. Then, for a terminated
/// patron, the entries of rule 5 of brief 060 are worked out again from the stored termination, and for another patron,
/// the charges that take money out of the deposit get their <c>FROM_DEPOSIT</c> credit. Every check is made before the
/// first write, so a refusal writes nothing. It never records a payment, and the patron is not told (rule 10).
/// </summary>
public sealed class FinishDepositUseCase(
    FinesPatronReader patrons,
    IPatronAccountGateway accounts,
    DepositReader deposits,
    DepositWithdrawal withdrawal) : IUseCase<FinishDepositRequest, FinesRecordedResponse>
{
    public async Task<ApplicationResult<FinesRecordedResponse>> ExecuteAsync(
        FinishDepositRequest request,
        CancellationToken cancellationToken)
    {
        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier);
        }

        var (patron, patronError) = await patrons.ReadAsync(patronId, cancellationToken);
        if (patronError is not null)
        {
            return Failure(patronError, patronId);
        }

        // The deposit held already counts a credit that Koha stored but did not apply, so a second credit would be wrong
        // (part 5).
        var account = await accounts.ReadAccountAsync(patronId, cancellationToken);
        var unappliedCredit = FinesRules.Round(account.UnappliedCredit);
        if (unappliedCredit > 0m)
        {
            return Failure(FineErrorDefinitions.UnappliedCredit, amount: FinesRules.Format(unappliedCredit));
        }

        var deposit = await deposits.ReadAsync(patronId, cancellationToken);
        var termination = patron!.Termination;
        if (!deposit.IsUnfinished(termination is not null))
        {
            return Failure(DepositErrorDefinitions.NothingToFinish);
        }

        // Koha can record a charge a second time after the backend stopped waiting for it (part 5, "A late write"). Staff
        // then correct one of the two (brief 061, part 5).
        var waiting = FinesRules.Round(deposit.Unsettled.Sum(charge => charge.Owed));
        if (waiting > deposit.Held)
        {
            return Failure(DepositErrorDefinitions.CannotFinish);
        }

        // Brief 061, rule 5: the credit that each DEPOSIT charge of a correction lacks. An entry is
        // reversed once, so a further charge of the same correction was recorded twice. FROM_DEPOSIT settles that one,
        // which leaves the deposit held as it is.
        List<(AccountCharge Charge, string CreditType)> corrections = [];
        HashSet<int> reversed = [];
        foreach (var charge in deposit.UnfinishedCorrections)
        {
            var entryId = CorrectionNote.EntryOf(charge.Note)!.Value;
            if (deposit.HasReversingCredit(entryId) || !reversed.Add(entryId))
            {
                corrections.Add((charge, CreditTypes.FromDeposit));
            }
            else if (CorrectionRules.ReversalOf(deposit.Charge(entryId)?.DebitType) is not { } reversal)
            {
                // Minioasis writes this note only for an entry that it can reverse, so the entry was edited in Koha.
                return Failure(KohaErrorDefinitions.InvalidResponse);
            }
            else if (termination is not null)
            {
                // Koha recorded the charge after the termination had moved the deposit. The reversing credit would give
                // the patron a deposit again, and the termination would then be recorded a second time.
                return Failure(DepositErrorDefinitions.CannotFinish);
            }
            else
            {
                corrections.Add((charge, reversal));
            }
        }

        if (termination is { Reason: null })
        {
            // Without the reason, Minioasis cannot know whether the deposit was handed back, donated, or kept.
            return Failure(KohaErrorDefinitions.InvalidResponse);
        }

        foreach (var (charge, creditType) in corrections)
        {
            await accounts.CreditChargeAsync(patronId, creditType, charge.Owed, charge.Id, charge.Note!, cancellationToken);
        }

        if (termination is null)
        {
            if (waiting > 0m)
            {
                await accounts.TakeFromDepositAsync(
                    patronId,
                    waiting,
                    [.. deposit.Unsettled.Select(charge => charge.Id)],
                    cancellationToken);
            }
        }
        else if (deposit.Held > 0m)
        {
            await withdrawal.CloseAsync(patronId, termination, deposit.Held, account.OwedCharges, cancellationToken);
        }

        return ApplicationResult<FinesRecordedResponse>.Success(new FinesRecordedResponse(patronId.ToString()));
    }

    private static ApplicationResult<FinesRecordedResponse> Failure(
        ApplicationErrorDefinition definition,
        PatronId? patronId = null,
        string? amount = null) =>
        FinesFailure.Of<FinesRecordedResponse>(definition, patronId, amount);
}
