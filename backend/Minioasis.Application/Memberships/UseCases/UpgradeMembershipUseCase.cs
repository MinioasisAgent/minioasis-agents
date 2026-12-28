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
/// Upgrades a patron's membership (brief 029, rules 1 to 5), and refuses a terminated patron (brief 030, rule 4). Every check is made before the first write, and the guard
/// of rule 4 compares the amount and the expiration date that the dialog showed with the calculation. The writes are
/// a charge of the amount, the new category, and a payment for that charge, in this order; after a write fails, no
/// further write is made (part 5). Only an upgrade that made these writes is announced to the patron (brief 038, step
/// 13), and only then is the fee paid saved, whose failure changes neither the notice nor the answer (rule 11).
/// </summary>
public sealed class UpgradeMembershipUseCase(
    MembershipReader reader,
    IMembershipGateway memberships,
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
        if (membership.IsTerminated)
        {
            return Failure(PatronErrorDefinitions.Terminated);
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

        var quote = MembershipRules.Quote(membership, context.CurrentType, newType, today);
        if (quote.Amount < 0m)
        {
            return Failure(MembershipErrorDefinitions.CreditExceedsFee);
        }

        if (change.Amount != quote.Amount || change.ExpiryDate != membership.ExpiryDate)
        {
            return Failure(MembershipErrorDefinitions.Changed);
        }

        return await WriteAsync(patronId, membership, quote, MembershipRules.PaidToday(newType), cancellationToken);
    }

    /// <summary>Rule 5 and part 5: an amount of 0 skips the charge and the payment.</summary>
    private async Task<ApplicationResult<UpgradeResponse>> WriteAsync(
        PatronId patronId,
        StoredMembership membership,
        UpgradeOptionResponse quote,
        PaidFee paidFee,
        CancellationToken cancellationToken)
    {
        ChargeId? charge = null;
        if (quote.Amount > 0m)
        {
            charge = await memberships.ChargeAsync(patronId, MembershipCharge.Upgrade, quote.Amount, cancellationToken);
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

        if (charge is not null)
        {
            try
            {
                await memberships.RecordPaymentAsync(patronId, charge, quote.Amount, cancellationToken);
            }
            catch (KohaFailedException)
            {
                return Answer(quote, MembershipPayment.NotConfirmed, UpgradeStep.Payment);
            }
        }

        notices.Send([new PatronNotice.MembershipUpgraded(patronId, quote.PatronTypeName, quote.Amount, quote.ExpiryDate)]);
        await paidFees.SaveAsync(patronId, membership, paidFee, cancellationToken);
        return Answer(quote, charge is null ? MembershipPayment.None : MembershipPayment.Recorded, stoppedAt: null);
    }

    private static ApplicationResult<UpgradeResponse> Answer(UpgradeOptionResponse quote, MembershipPayment payment, UpgradeStep? stoppedAt) =>
        ApplicationResult<UpgradeResponse>.Success(
            new UpgradeResponse(quote.PatronTypeId, quote.ExpiryDate, quote.Amount, payment, stoppedAt));

    private static ApplicationResult<UpgradeResponse> Failure(ApplicationErrorDefinition definition, PatronId? patronId = null) =>
        MembershipFailure.Of<UpgradeResponse>(definition, patronId);
}
