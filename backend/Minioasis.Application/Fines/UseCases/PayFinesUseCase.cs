using Minioasis.Application.Deposits.Errors;
using Minioasis.Application.Deposits.UseCases;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Errors;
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
/// Records payment of every charge that can be paid now (brief 022, rules 2 and 3; brief 037, rule 5). The account is
/// read for the unapplied credit, then the deposit, which must have no unfinished movement (brief 060, rule 6), and
/// then the owed charges immediately before the write. The charges still on loan (brief 037, rule 2) are left owed. The
/// payment is sent only when there is no unapplied credit and the total of the other owed charges (brief 060, rule 8),
/// in cents, is the amount that staff saw; it names exactly those charges, so that Koha sets it against them only. So a
/// repeated press after a lost answer writes nothing (brief 022, part 5). After the payment, the patron is told (brief
/// 038, step 13).
/// </summary>
public sealed class PayFinesUseCase(
    FinesPatronReader patrons,
    IPatronAccountGateway accounts,
    DepositReader deposits,
    IPatronNoticeGateway notices) : IUseCase<PayFinesRequest, FinesRecordedResponse>
{
    public async Task<ApplicationResult<FinesRecordedResponse>> ExecuteAsync(
        PayFinesRequest request,
        CancellationToken cancellationToken)
    {
        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier);
        }

        if (request.Amount is not (> 0m and var amount) || FinesRules.Round(amount) != amount)
        {
            return Failure(RequestErrorDefinitions.InvalidRequest);
        }

        var (patron, patronError) = await patrons.ReadAsync(patronId, cancellationToken);
        if (patronError is not null)
        {
            return Failure(patronError, patronId);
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

        var owedCharges = await accounts.ListOwedChargesAsync(patronId, cancellationToken);

        List<int> payableCharges = [];
        var payable = 0m;
        foreach (var charge in owedCharges.Where(charge => FinesRules.IsPayable(charge.Owed, charge.DebitType, charge.Status, charge.CheckoutId)))
        {
            payableCharges.Add(charge.Id);
            payable += charge.Owed;
        }

        payable = FinesRules.Round(payable);
        if (payable <= 0)
        {
            return Failure(FineErrorDefinitions.NothingOwed);
        }

        if (payable != amount)
        {
            return Failure(FineErrorDefinitions.AmountChanged, amount: FinesRules.Format(payable));
        }

        await accounts.PayChargesAsync(patronId, payable, payableCharges, cancellationToken);
        notices.Send([new PatronNotice.FinesPaid(patronId, patron.CardNumber, payable)]);
        return ApplicationResult<FinesRecordedResponse>.Success(new FinesRecordedResponse(patronId.ToString()));
    }

    private static ApplicationResult<FinesRecordedResponse> Failure(
        ApplicationErrorDefinition definition,
        PatronId? patronId = null,
        string? amount = null) =>
        FinesFailure.Of<FinesRecordedResponse>(definition, patronId, amount);
}
