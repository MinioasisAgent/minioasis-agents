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
/// 8). Every check is made before the first write, and the guard of rule 4 compares the fee and the expiration date
/// that the dialog showed with Koha's. The writes are a charge of the fee, the booking of a type when one is needed,
/// the new expiration date, the deletion of the attribute <c>TERMINATED</c> for a terminated patron, and a payment for
/// the charge, in this order; after a write fails, no further write is made (part 5). Only a renewal that made every
/// of these writes is announced to the patron, with the deposit that a terminated patron paid to rejoin (brief 038, step
/// 13), and only then is the fee paid saved, whose failure changes neither the notice nor the answer (rule 11).
/// </summary>
public sealed class RenewMembershipUseCase(
    MembershipReader reader,
    IMembershipGateway memberships,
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

        if (membership.Booking is { } booking && !string.Equals(booking.PatronTypeId, newType.Code, StringComparison.Ordinal))
        {
            var bookedName = context.TypeOf(booking.PatronTypeId) is { } bookedType ? MembershipRules.Name(bookedType) : booking.PatronTypeId;
            return MembershipFailure.TypeBooked<RenewalResponse>(bookedName, booking.From);
        }

        var fee = MembershipRules.Round(newType.EnrolmentFee);
        if (change.Amount != fee || change.ExpiryDate != membership.ExpiryDate)
        {
            return Failure(MembershipErrorDefinitions.Changed);
        }

        var typeChangesOn = term.TypeChangesOn(newType.Code);

        // A booking is written only for a membership that does not restart, a type that is not the current one, and when
        // none is stored.
        var needsBooking = !term.Restarts
            && term.Membership.Booking is null
            && !string.Equals(newType.Code, term.Membership.CategoryCode, StringComparison.Ordinal);
        // Brief 030, rule 9: a terminated patron pays the whole deposit again to rejoin.
        var plan = new RenewalPlan(
            fee,
            MembershipRules.PaidToday(newType),
            membership.IsTerminated ? newType.DepositOrZero : null,
            needsBooking ? new BookedType(newType.Code, term.Start) : null,
            new MembershipUpdate(term.Restarts ? newType.Code : membership.CategoryCode, newMembership.ExpiryDate, term.Today),
            term.Restarts || typeChangesOn is null ? null : new BookedType(newType.Code, typeChangesOn.Value));
        return await WriteAsync(patronId, membership, plan, cancellationToken);
    }

    /// <summary>Rule 7 and part 5: a fee of 0 skips the charge and the payment.</summary>
    private async Task<ApplicationResult<RenewalResponse>> WriteAsync(
        PatronId patronId,
        StoredMembership membership,
        RenewalPlan plan,
        CancellationToken cancellationToken)
    {
        ChargeId? charge = null;
        if (plan.Fee > 0m)
        {
            charge = await memberships.ChargeAsync(patronId, MembershipCharge.Renewal, plan.Fee, cancellationToken);
        }

        // Part 5: when the first write fails, the failure is the answer; when a later write fails, the answer names the
        // step at which the renewal stopped.
        var written = charge is not null;
        if (plan.NewBooking is { } booking)
        {
            try
            {
                await memberships.BookPatronTypeAsync(patronId, booking.PatronTypeId, booking.From, cancellationToken);
            }
            catch (KohaFailedException) when (written)
            {
                return Answer(plan, charge, RenewalStep.NextType);
            }

            written = true;
        }

        try
        {
            await memberships.UpdateMembershipAsync(patronId, membership, plan.Update, cancellationToken);
        }
        catch (KohaFailedException) when (written)
        {
            return Answer(plan, charge, RenewalStep.Membership);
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
                return Answer(plan, charge, RenewalStep.Termination);
            }
        }

        if (charge is not null)
        {
            try
            {
                await memberships.RecordPaymentAsync(patronId, charge, plan.Fee, cancellationToken);
            }
            catch (KohaFailedException)
            {
                return Answer(plan, charge, RenewalStep.Payment);
            }
        }

        notices.Send([new PatronNotice.MembershipRenewed(patronId, plan.Fee, plan.Update.ExpiryDate!.Value, plan.RejoiningDeposit)]);
        await paidFees.SaveAsync(patronId, membership, plan.PaidFee, cancellationToken);
        return Answer(plan, charge, stoppedAt: null, paymentRecorded: charge is not null);
    }

    private static ApplicationResult<RenewalResponse> Answer(
        RenewalPlan plan,
        ChargeId? charge,
        RenewalStep? stoppedAt,
        bool paymentRecorded = false) =>
        ApplicationResult<RenewalResponse>.Success(new RenewalResponse(
            plan.Update.ExpiryDate!.Value,
            plan.Next?.PatronTypeId,
            plan.Next?.From,
            plan.Fee,
            charge is null ? MembershipPayment.None : paymentRecorded ? MembershipPayment.Recorded : MembershipPayment.NotConfirmed,
            stoppedAt));

    private static ApplicationResult<RenewalResponse> Failure(ApplicationErrorDefinition definition, PatronId? patronId = null) =>
        MembershipFailure.Of<RenewalResponse>(definition, patronId);

    /// <summary>
    /// What a renewal writes: the fee, the fee paid with the type that it is for, the booking when one is needed, and the
    /// change of the record; the type that is booked after the renewal, which the answer names; and the deposit that a
    /// terminated patron pays to rejoin, which only the notice names.
    /// </summary>
    private sealed record RenewalPlan(
        decimal Fee,
        PaidFee PaidFee,
        decimal? RejoiningDeposit,
        BookedType? NewBooking,
        MembershipUpdate Update,
        BookedType? Next);

    private sealed record BookedType(string PatronTypeId, DateOnly From);
}
