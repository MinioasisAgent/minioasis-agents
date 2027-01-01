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
/// Collects or hands back the difference between the deposit due and the deposit held (brief 060, rules 1 to 3). It
/// writes only when Koha gives the difference that staff saw, in cents, and that difference is not 0, so a repeated
/// press after a lost answer writes nothing. After a write fails, no further write is made. The patron is not told
/// (rule 10).
/// </summary>
public sealed class SettleDepositUseCase(
    FinesPatronReader patrons,
    IPatronAccountGateway accounts,
    DepositReader deposits,
    DepositWithdrawal withdrawal) : IUseCase<SettleDepositRequest, FinesRecordedResponse>
{
    public async Task<ApplicationResult<FinesRecordedResponse>> ExecuteAsync(
        SettleDepositRequest request,
        CancellationToken cancellationToken)
    {
        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier);
        }

        if (request.Difference is not { } difference || FinesRules.Round(difference) != difference)
        {
            return Failure(RequestErrorDefinitions.InvalidRequest);
        }

        var (patron, due, patronError) = await patrons.ReadWithDepositDueAsync(patronId, cancellationToken);
        if (patronError is not null)
        {
            return Failure(patronError, patronId);
        }

        var account = await accounts.ReadAccountAsync(patronId, cancellationToken);
        var unappliedCredit = FinesRules.Round(account.UnappliedCredit);
        if (unappliedCredit > 0m)
        {
            return Failure(FineErrorDefinitions.UnappliedCredit, amount: FinesRules.Format(unappliedCredit));
        }

        var deposit = await deposits.ReadAsync(patronId, cancellationToken);
        if (deposit.Refusal(patron!.Termination is not null) is { } refusal)
        {
            return Failure(refusal);
        }

        if (difference == 0m || difference != due - deposit.Held)
        {
            return Failure(DepositErrorDefinitions.Changed);
        }

        if (difference > 0m)
        {
            var collected = await accounts.AddChargeAsync(patronId, DebitTypes.Deposit, difference, note: null, cancellationToken);
            await accounts.PayChargesAsync(patronId, difference, [collected], cancellationToken);
        }
        else
        {
            await withdrawal.HandBackAsync(patronId, -difference, cancellationToken);
        }

        return ApplicationResult<FinesRecordedResponse>.Success(new FinesRecordedResponse(patronId.ToString()));
    }

    private static ApplicationResult<FinesRecordedResponse> Failure(
        ApplicationErrorDefinition definition,
        PatronId? patronId = null,
        string? amount = null) =>
        FinesFailure.Of<FinesRecordedResponse>(definition, patronId, amount);
}
