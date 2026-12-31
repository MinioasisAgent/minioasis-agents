using Minioasis.Application.Deposits.Errors;
using Minioasis.Application.Deposits.Requests;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Deposits.UseCases;

/// <summary>
/// Finishes a deposit movement that stopped half-way, and repeats only what is missing (brief 060, rule 7). For a
/// terminated patron, it works out the entries of rule 5 again from the stored termination. For another patron, it adds
/// the credit for the <c>DEPOSIT_OUT</c> charge that waits for it. It refuses, without a write, when the charges that
/// wait for their credit exceed the deposit held (part 3). It never records a payment, and the patron is not told
/// (rule 10).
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

        // Koha can record a charge a second time after the backend stopped waiting for it (part 5, "A late write").
        var waiting = FinesRules.Round(deposit.Unsettled.Sum(charge => charge.Owed));
        if (waiting > deposit.Held)
        {
            return Failure(DepositErrorDefinitions.CannotFinish);
        }

        if (termination is null)
        {
            await accounts.TakeFromDepositAsync(
                patronId,
                waiting,
                [.. deposit.Unsettled.Select(charge => charge.Id)],
                cancellationToken);
        }
        else if (termination.Reason is null)
        {
            // Without the reason, Minioasis cannot know whether the deposit was handed back, donated, or kept.
            return Failure(KohaErrorDefinitions.InvalidResponse);
        }
        else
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
