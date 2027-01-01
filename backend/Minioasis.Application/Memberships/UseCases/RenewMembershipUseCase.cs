using Minioasis.Application.Deposits.Errors;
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
/// Renews a patron's membership (brief 029, rules 6 to 8), which also lets a terminated patron rejoin (brief 030, rule
/// 8), and refuses a patron whose deposit is unfinished or unpaid (brief 060, part 3). Every check is made before the
/// first write, and the guard of rule 4 compares the fee, the deposit difference, and the expiration date that the
/// dialog showed with Koha's. The writes are a charge of the fee, the booking of a type when one is needed, the new
/// expiration date, the deletion of the attribute <c>TERMINATED</c> for a terminated patron, and the entries of
/// <see cref="MembershipSettlement"/>, in this order (brief 060, rule 4); after a write fails, no further write is made
/// (part 5). Only a renewal that made every of these writes is announced to the patron, with the deposit that a
/// terminated patron paid to rejoin (brief 038, step 13), and only then is the fee paid saved, whose failure changes
/// neither the notice nor the answer (rule 11).
/// </summary>
public sealed class RenewMembershipUseCase(
    MembershipReader reader,
    IMembershipGateway memberships,
    IPatronAccountGateway accounts,
    DepositReader deposits,
    MembershipSettlement settlement,
    PaidFeeSaving paidFees,
    IPatronNoticeGateway notices,
    LibraryCalendar calendar) : IUseCase<ChangeMembershipRequest, RenewalResponse>
{
    public async Task<ApplicationResult<RenewalResponse>> ExecuteAsync(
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

        var membership = context.Membership;
        var term = RenewalTerm.Of(membership, calendar.Today());
        var newMembership = PatronMembership.StartingOn(term.Start, newType.MembershipMonths);
        if (newMembership is null)
        {
            return Failure(PatronErrorDefinitions.UnusableMembershipLength);
        }

        var deposit = await deposits.ReadAsync(patronId, cancellationToken);
        if (deposit.IsUnfinished(membership.IsTerminated))
        {
            return Failure(DepositErrorDefinitions.Unfinished);
        }

        if (deposit.Unpaid > 0m)
        {
            return Failure(DepositErrorDefinitions.Unpaid);
        }

        if (membership.Booking is { } booking && !string.Equals(booking.PatronTypeId, newType.Code, StringComparison.Ordinal))
        {
            var bookedName = context.TypeOf(booking.PatronTypeId) is { } bookedType ? MembershipRules.Name(bookedType) : booking.PatronTypeId;
            return MembershipFailure.TypeBooked<RenewalResponse>(bookedName, booking.From);
        }

        var fee = MembershipRules.Round(newType.EnrolmentFee);
        var depositDifference = newType.DepositOrZero - deposit.Held;
        if (change.Amount != fee || change.DepositDifference != depositDifference || change.ExpiryDate != membership.ExpiryDate)
        {
            return Failure(MembershipErrorDefinitions.Changed);
        }

        var typeChangesOn = term.TypeChangesOn(newType.Code);

        // A booking is written only for a membership that does not restart, a type that is not the current one, and when
        // none is stored.
        var needsBooking = !term.Restarts
            && term.Membership.Booking is null
            && !string.Equals(newType.Code, term.Membership.CategoryCode, StringComparison.Ordinal);
        var plan = new RenewalPlan(
            fee,
            MembershipRules.PaidToday(newType),
            depositDifference,
            needsBooking ? new BookedType(newType.Code, term.Start) : null,
            new MembershipUpdate(term.Restarts ? newType.Code : membership.CategoryCode, newMembership.ExpiryDate, term.Today),
            term.Restarts || typeChangesOn is null ? null : new BookedType(newType.Code, typeChangesOn.Value));
        return await WriteAsync(patronId, membership, plan, cancellationToken);
    }

    /// <summary>Rule 7 and part 5: a fee of 0 skips its charge.</summary>
    private async Task<ApplicationResult<RenewalResponse>> WriteAsync(
        PatronId patronId,
        StoredMembership membership,
        RenewalPlan plan,
        CancellationToken cancellationToken)
    {
        int? charge = null;
        if (plan.Fee > 0m)
        {
            charge = await accounts.AddChargeAsync(patronId, DebitTypes.Renewal, plan.Fee, note: null, cancellationToken);
        }

        // Part 5: when the first write fails, the failure is the answer; when a later write fails, the answer names the
        // step at which the renewal stopped.
        var written = charge is not null;
        var notPaid = MembershipSettlement.BeforePayment(plan.Fee, plan.DepositDifference);
        if (plan.NewBooking is { } booking)
        {
            try
            {
                await memberships.BookPatronTypeAsync(patronId, booking.PatronTypeId, booking.From, cancellationToken);
            }
            catch (KohaFailedException) when (written)
            {
                return Answer(plan, notPaid, RenewalStep.NextType);
            }

            written = true;
        }

        try
        {
            await memberships.UpdateMembershipAsync(patronId, membership, plan.Update, cancellationToken);
        }
        catch (KohaFailedException) when (written)
        {
            return Answer(plan, notPaid, RenewalStep.Membership);
        }

        // Brief 030, rule 8: a terminated patron rejoins once the membership is renewed.
        if (membership.TerminationId is { } terminationId)
        {
            try
            {
                await memberships.RemoveAttributeAsync(patronId, terminationId, cancellationToken);
            }
            catch (KohaFailedException)
            {
                return Answer(plan, notPaid, RenewalStep.Termination);
            }
        }

        var (payment, stoppedAt) = await settlement.SettleAsync(patronId, charge, plan.Fee, plan.DepositDifference, cancellationToken);
        if (stoppedAt is { } step)
        {
            return Answer(plan, payment, step == MoneyStep.Deposit ? RenewalStep.Deposit : RenewalStep.Payment);
        }

        // Brief 060, rule 10: only a rejoining patron's notice states the deposit collected.
        decimal? rejoiningDeposit = membership.IsTerminated ? plan.DepositDifference : null;
        notices.Send([new PatronNotice.MembershipRenewed(patronId, plan.Fee, plan.Update.ExpiryDate!.Value, rejoiningDeposit)]);
        await paidFees.SaveAsync(patronId, membership, plan.PaidFee, cancellationToken);
        return Answer(plan, payment, stoppedAt: null);
    }

    private static ApplicationResult<RenewalResponse> Answer(RenewalPlan plan, MembershipPayment payment, RenewalStep? stoppedAt) =>
        ApplicationResult<RenewalResponse>.Success(new RenewalResponse(
            plan.Update.ExpiryDate!.Value,
            plan.Next?.PatronTypeId,
            plan.Next?.From,
            plan.Fee,
            payment,
            stoppedAt));

    private static ApplicationResult<RenewalResponse> Failure(ApplicationErrorDefinition definition, PatronId? patronId = null) =>
        MembershipFailure.Of<RenewalResponse>(definition, patronId);

    /// <summary>
    /// What a renewal writes: the fee, the fee paid with the type that it is for, the deposit difference, the booking
    /// when one is needed, and the change of the record; and the type that is booked after the renewal, which the
    /// answer names.
    /// </summary>
    private sealed record RenewalPlan(
        decimal Fee,
        PaidFee PaidFee,
        decimal DepositDifference,
        BookedType? NewBooking,
        MembershipUpdate Update,
        BookedType? Next);

    private sealed record BookedType(string PatronTypeId, DateOnly From);
}
