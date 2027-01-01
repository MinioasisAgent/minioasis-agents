using Minioasis.Application.Deposits.Errors;
using Minioasis.Application.Deposits.UseCases;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Notices.Abstractions;
using Minioasis.Application.Notices.Models;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// Waives one whole charge for the reason that staff typed (brief 022, rules 2, 3, and 5). The charge is read through
/// the patron, so that a charge of another patron is not found; then the account is read immediately before the write,
/// and the waiver is sent only when there is no unapplied credit and no unfinished deposit movement, the charge is not
/// a deposit entry (brief 060, part 3), it still owes something, and it is not the fine of a book still on loan (brief
/// 037, rule 3), because Koha's nightly job would raise a waived growing fine again (brief 037, decision 3). So a
/// repeated press after a lost answer writes nothing (part 5). After the waiver, the patron is told (brief 038, step
/// 13).
/// </summary>
public sealed class WaiveChargeUseCase(
    FinesPatronReader patrons,
    IPatronAccountGateway accounts,
    DepositReader deposits,
    IPatronNoticeGateway notices) : IUseCase<WaiveChargeRequest, FinesRecordedResponse>
{
    /// <summary>The most characters of a reason after trimming (brief 022, decision 13).</summary>
    private const int MaxReasonLength = 200;

    public async Task<ApplicationResult<FinesRecordedResponse>> ExecuteAsync(
        WaiveChargeRequest request,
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

        if (request.Reason?.Trim() is not { Length: >= 1 and <= MaxReasonLength } reason)
        {
            return Failure(RequestErrorDefinitions.InvalidRequest);
        }

        var (patron, patronError) = await patrons.ReadAsync(patronId, cancellationToken);
        if (patronError is not null)
        {
            return Failure(patronError, patronId);
        }

        var charge = await accounts.ReadChargeAsync(patronId, chargeId, cancellationToken);
        if (charge is null)
        {
            return Failure(FineErrorDefinitions.ChargeNotFound);
        }

        var account = await accounts.ReadAccountAsync(patronId, cancellationToken);

        var unappliedCredit = FinesRules.Round(account.UnappliedCredit);
        if (unappliedCredit > 0)
        {
            return Failure(FineErrorDefinitions.UnappliedCredit, amount: FinesRules.Format(unappliedCredit));
        }

        var deposit = await deposits.ReadAsync(patronId, cancellationToken);
        if (deposit.IsUnfinished(patron!.Termination is not null))
        {
            return Failure(DepositErrorDefinitions.Unfinished);
        }

        if (FinesRules.IsDepositEntry(charge.DebitType))
        {
            return Failure(FineErrorDefinitions.NotWaivable);
        }

        if (FinesRules.Round(charge.Owed) <= 0)
        {
            return Failure(FineErrorDefinitions.AlreadySettled);
        }

        if (FinesRules.IsStillOnLoan(charge.Status, charge.CheckoutId))
        {
            return Failure(FineErrorDefinitions.BookNotReturned);
        }

        await accounts.WaiveAsync(patronId, chargeId, charge.Owed, reason, cancellationToken);
        notices.Send([new PatronNotice.ChargeWaived(
            patronId,
            patron.CardNumber,
            FinesRules.ChargeKind(charge.DebitType),
            FinesRules.Round(charge.Owed))]);
        return ApplicationResult<FinesRecordedResponse>.Success(new FinesRecordedResponse(patronId.ToString()));
    }

    private static ApplicationResult<FinesRecordedResponse> Failure(
        ApplicationErrorDefinition definition,
        PatronId? patronId = null,
        string? amount = null) =>
        FinesFailure.Of<FinesRecordedResponse>(definition, patronId, amount);
}
