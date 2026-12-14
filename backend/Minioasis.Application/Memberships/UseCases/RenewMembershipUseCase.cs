using Minioasis.Application.Fines.Models;
using Minioasis.Application.Memberships.Abstractions;
using Minioasis.Application.Memberships.Errors;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Memberships.Outcomes;
using Minioasis.Application.Memberships.Requests;
using Minioasis.Application.Memberships.Responses;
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
/// the charge, in this order; after a write fails, no further write is made (part 5).
/// </summary>
public sealed class RenewMembershipUseCase(
    MembershipReader reader,
    IMembershipGateway memberships,
    LibraryCalendar calendar) : IUseCase<ChangeMembershipRequest, RenewalResponse>
{
    private const string Operation = MembershipOperationNames.Renew;

    public async Task<ApplicationResult<RenewalResponse>> ExecuteAsync(
        ChangeMembershipRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier);
        }

        if (!MembershipChange.TryCreate(request, out var change))
        {
            return Failure(MembershipErrorDefinitions.InvalidRequest);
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
            return MembershipFailure.TypeBooked<RenewalResponse>(bookedName, booking.From, Operation);
        }

        var fee = MembershipRules.Round(newType.EnrolmentFee);
        if (change.Amount != fee || change.ExpiryDate != membership.ExpiryDate)
        {
            return Failure(MembershipErrorDefinitions.Changed);
        }

        var typeChangesOn = term.TypeChangesOn(newType.Code);
        var plan = new RenewalPlan(
            fee,
            term.NeedsBooking(newType.Code) ? new BookedType(newType.Code, term.Start) : null,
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
            var charged = await memberships.ChargeAsync(patronId, MembershipCharge.Renewal, plan.Fee, cancellationToken);
            if (!charged.IsDone)
            {
                return Failure(MembershipReader.ErrorOf(charged.Outcome));
            }

            charge = charged.Value;
        }

        var written = charge is not null;
        if (plan.NewBooking is { } booking)
        {
            var booked = await memberships.BookPatronTypeAsync(patronId, booking.PatronTypeId, booking.From, cancellationToken);
            if (booked != MembershipGatewayOutcome.Done)
            {
                return written ? Answer(plan, charge, RenewalStep.NextType) : Failure(MembershipReader.ErrorOf(booked));
            }

            written = true;
        }

        var updated = await memberships.UpdateMembershipAsync(patronId, membership, plan.Update, cancellationToken);
        if (updated != MembershipGatewayOutcome.Done)
        {
            return written ? Answer(plan, charge, RenewalStep.Membership) : Failure(MembershipReader.ErrorOf(updated));
        }

        // Brief 030, rule 8: a terminated patron rejoins once the membership is renewed.
        if (membership.TerminationId is { } terminationId
            && await memberships.RemoveAttributeAsync(patronId, terminationId, cancellationToken) != MembershipGatewayOutcome.Done)
        {
            return Answer(plan, charge, RenewalStep.Termination);
        }

        if (charge is null)
        {
            return Answer(plan, charge, stoppedAt: null);
        }

        var paid = await memberships.RecordPaymentAsync(patronId, charge, plan.Fee, cancellationToken);
        return paid == MembershipGatewayOutcome.Done
            ? Answer(plan, charge, stoppedAt: null, paymentRecorded: true)
            : Answer(plan, charge, RenewalStep.Payment);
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
        MembershipFailure.Of<RenewalResponse>(definition, Operation, patronId);

    /// <summary>
    /// What a renewal writes: the fee, the booking when one is needed, and the change of the record; and the type that
    /// is booked after the renewal, which the answer names.
    /// </summary>
    private sealed record RenewalPlan(decimal Fee, BookedType? NewBooking, MembershipUpdate Update, BookedType? Next);

    private sealed record BookedType(string PatronTypeId, DateOnly From);
}
