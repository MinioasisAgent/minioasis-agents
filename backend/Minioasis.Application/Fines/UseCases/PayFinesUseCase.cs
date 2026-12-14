using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Errors;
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
/// Records payment of the whole amount a patron owes (brief 022, rules 2 to 4). The account is read immediately
/// before the write; the payment is sent only when there is no unapplied credit and the amount owed, in cents, is the
/// amount that staff saw. So a repeated press after a lost answer writes nothing (part 5). After Koha has recorded the
/// payment, the deferrals of the charges that it settled are deleted (brief 030, rule 5).
/// </summary>
public sealed class PayFinesUseCase(
    FinesPatronReader patrons,
    IPatronAccountGateway accounts,
    DeferralCleanup deferrals) : IUseCase<PayFinesRequest, FinesRecordedResponse>
{
    public async Task<ApplicationResult<FinesRecordedResponse>> ExecuteAsync(
        PayFinesRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier);
        }

        if (request.Amount is not (> 0m and var amount) || FinesRules.Round(amount) != amount)
        {
            return Failure(FineErrorDefinitions.InvalidRequest);
        }

        var (patron, patronError) = await patrons.ReadAsync(patronId, cancellationToken);
        if (patronError is not null)
        {
            return Failure(patronError, patronId);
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

        var owed = FinesRules.Round(account.Value.Owed);
        if (owed <= 0)
        {
            return Failure(FineErrorDefinitions.NothingOwed);
        }

        if (owed != amount)
        {
            return Failure(FineErrorDefinitions.AmountChanged, amount: FinesRules.Format(owed));
        }

        var outcome = await accounts.PayAsync(patronId, owed, cancellationToken);
        if (outcome != FinesGatewayOutcome.Done)
        {
            return Failure(FinesRules.ErrorOf(outcome));
        }

        await deferrals.RemoveAsync(patronId, patron!, account.Value.OwedCharges.Keys, cancellationToken);
        return ApplicationResult<FinesRecordedResponse>.Success(new FinesRecordedResponse(patronId.ToString()));
    }

    private static ApplicationResult<FinesRecordedResponse> Failure(
        ApplicationErrorDefinition definition,
        PatronId? patronId = null,
        string? amount = null) =>
        FinesFailure.Of<FinesRecordedResponse>(definition, FineOperationNames.Pay, patronId, amount);
}
