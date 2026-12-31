using Minioasis.Application.Deposits.UseCases;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Memberships.Abstractions;
using Minioasis.Application.Memberships.Errors;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Memberships.Requests;
using Minioasis.Application.Memberships.Responses;
using Minioasis.Application.Notices.Abstractions;
using Minioasis.Application.Notices.Models;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Memberships.UseCases;

/// <summary>
/// Upgrades a patron's membership (brief 029, rules 1 to 5), and refuses a patron who is terminated (brief 030, rule 4)
/// or whose deposit is unfinished or unpaid (brief 060, part 3). Every check is made before the first write, and the
/// guard of rule 4 compares the amount, the deposit difference, and the expiration date that the dialog showed with the
/// calculation. The writes are a charge of the amount, the new category, and the entries of
/// <see cref="MembershipSettlement"/>, in this order (brief 060, rule 4); after a write fails, no further write is made
/// (part 5). Only an upgrade that made these writes is announced to the patron (brief 038, step 13), and only then is
/// the fee paid saved, whose failure changes neither the notice nor the answer (rule 11).
/// </summary>
public sealed class UpgradeMembershipUseCase(
    MembershipReader reader,
    IMembershipGateway memberships,
    IPatronAccountGateway accounts,
    DepositReader deposits,
    MembershipSettlement settlement,
    PaidFeeSaving paidFees,
    IPatronNoticeGateway notices,
    LibraryCalendar calendar) : IUseCase<ChangeMembershipRequest, UpgradeResponse>
{
    public async Task<ApplicationResult<UpgradeResponse>> ExecuteAsync(
        ChangeMembershipRequest request,
        CancellationToken cancellationToken)
    {
        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier);
        }

        if (!MembershipChange.TryCreate(request, out var change))
        {
            return Failure(RequestErrorDefinitions.InvalidRequest);
        }

        var (context, error) = await reader.ReadAsync(patronId, cancellationToken);
        if (error is not null)
        {
            return Failure(error, patronId);
        }

        var newType = context!.TypeOf(change.PatronTypeId);
        if (newType is null)
        {
            return Failure(PatronErrorDefinitions.InvalidPatronType);
        }

        if (MembershipRules.LengthInDays(newType.MembershipMonths) is null)
        {
            return Failure(PatronErrorDefinitions.UnusableMembershipLength);
        }

        var membership = context.Membership;
        var today = calendar.Today();
        var deposit = await deposits.ReadAsync(patronId, cancellationToken);
        if (deposit.Refusal(membership.IsTerminated) is { } refusal)
        {
            return Failure(refusal);
        }

        if (MembershipRules.IsExpired(membership.ExpiryDate, today))
        {
            return Failure(MembershipErrorDefinitions.Expired);
        }

        if (membership.Booking is { } booking)
        {
            var bookedName = context.TypeOf(booking.PatronTypeId) is { } bookedType ? MembershipRules.Name(bookedType) : booking.PatronTypeId;
            return MembershipFailure.TypeBooked<UpgradeResponse>(bookedName, booking.From);
        }

        if (!MembershipRules.IsUpgrade(context.CurrentType, newType))
        {
            return Failure(MembershipErrorDefinitions.NotAnUpgrade);
        }

        var quote = MembershipRules.Quote(membership, context.CurrentType, newType, deposit.Held, today);
        if (quote.Amount < 0m)
        {
            return Failure(MembershipErrorDefinitions.CreditExceedsFee);
        }

        if (change.Amount != quote.Amount || change.DepositDifference != quote.DepositDifference || change.ExpiryDate != membership.ExpiryDate)
        {
            return Failure(MembershipErrorDefinitions.Changed);
        }

        return await WriteAsync(patronId, membership, quote, MembershipRules.PaidToday(newType), cancellationToken);
    }

    /// <summary>Rule 5 and part 5: an amount of 0 skips its charge.</summary>
    private async Task<ApplicationResult<UpgradeResponse>> WriteAsync(
        PatronId patronId,
        StoredMembership membership,
        UpgradeOptionResponse quote,
        PaidFee paidFee,
        CancellationToken cancellationToken)
    {
        int? charge = null;
        if (quote.Amount > 0m)
        {
            charge = await accounts.AddChargeAsync(patronId, DebitTypes.Upgrade, quote.Amount, MembershipRules.Note(quote), cancellationToken);
        }

        // Part 5: when the first write fails, the failure is the answer; when a later write fails, the answer names the
        // step at which the upgrade stopped.
        var update = new MembershipUpdate(quote.PatronTypeId, quote.ExpiryChanges ? quote.ExpiryDate : null, DateRenewed: null);
        try
        {
            await memberships.UpdateMembershipAsync(patronId, membership, update, cancellationToken);
        }
        catch (KohaFailedException) when (charge is not null)
        {
            return Answer(quote, MembershipPayment.NotConfirmed, UpgradeStep.PatronType);
        }

        var (payment, stoppedAt) = await settlement.SettleAsync(patronId, charge, quote.Amount, quote.DepositDifference, cancellationToken);
        if (stoppedAt is { } step)
        {
            return Answer(quote, payment, step == MoneyStep.Deposit ? UpgradeStep.Deposit : UpgradeStep.Payment);
        }

        notices.Send([new PatronNotice.MembershipUpgraded(patronId, quote.PatronTypeName, quote.Amount, quote.ExpiryDate)]);
        await paidFees.SaveAsync(patronId, membership, paidFee, cancellationToken);
        return Answer(quote, payment, stoppedAt: null);
    }

    private static ApplicationResult<UpgradeResponse> Answer(UpgradeOptionResponse quote, MembershipPayment payment, UpgradeStep? stoppedAt) =>
        ApplicationResult<UpgradeResponse>.Success(
            new UpgradeResponse(quote.PatronTypeId, quote.ExpiryDate, quote.Amount, payment, stoppedAt));

    private static ApplicationResult<UpgradeResponse> Failure(ApplicationErrorDefinition definition, PatronId? patronId = null) =>
        MembershipFailure.Of<UpgradeResponse>(definition, patronId);
}
