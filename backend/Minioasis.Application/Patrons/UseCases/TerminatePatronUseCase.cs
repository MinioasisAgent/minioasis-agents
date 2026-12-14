using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.Outcomes;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Outcomes;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Patrons.UseCases;

/// <summary>
/// Terminates a patron (brief 030, rules 6 and 7, and decision 7). Every check is made before the first write: the
/// patron, an earlier termination, loans and reservations, unapplied credit as for a payment (brief 022, rule 3), and
/// the amount owed against the amount that the dialog showed, in cents. Then the attribute <c>TERMINATED</c> is stored,
/// and only after it, for "deposit withdrawn" and an amount owed above 0, one payment of the whole amount owed. When
/// the attribute fails, nothing is written; when the payment fails, the patron stays terminated (part 5).
/// </summary>
public sealed class TerminatePatronUseCase(
    FinesPatronReader patrons,
    IListPatronLoansGateway loans,
    IListPatronReservationsGateway reservations,
    IPatronAccountGateway accounts,
    IPatronMarkGateway marks,
    LibraryCalendar calendar) : IUseCase<TerminatePatronRequest, TerminationResponse>
{
    private const string Operation = PatronOperationNames.Terminate;

    public async Task<ApplicationResult<TerminationResponse>> ExecuteAsync(
        TerminatePatronRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier);
        }

        if (ReasonOf(request.Reason) is not { } reason
            || request.Owed is not (>= 0m and var shownOwed)
            || FinesRules.Round(shownOwed) != shownOwed)
        {
            return Failure(PatronErrorDefinitions.InvalidRequest);
        }

        var (patron, patronError) = await patrons.ReadAsync(patronId, cancellationToken);
        if (patronError is not null)
        {
            return Failure(patronError, patronId);
        }

        if (patron!.Termination is not null)
        {
            return Failure(PatronErrorDefinitions.Terminated);
        }

        if (await LoansOrReservationsAsync(patronId, cancellationToken) is { } busy)
        {
            return Failure(busy, patronId);
        }

        var account = await accounts.ReadAccountAsync(patronId, cancellationToken);
        if (!account.IsRead)
        {
            return Failure(FinesRules.ErrorOf(account.Outcome));
        }

        var unappliedCredit = FinesRules.Round(account.Value.UnappliedCredit);
        if (unappliedCredit > 0m)
        {
            return ApplicationResult<TerminationResponse>.Failure(new ApplicationError(
                FineErrorDefinitions.UnappliedCredit,
                Operation,
                new Dictionary<string, string> { ["amount"] = FinesRules.Format(unappliedCredit) }));
        }

        var owed = FinesRules.Round(account.Value.Owed);
        if (owed != shownOwed)
        {
            return Failure(PatronErrorDefinitions.OwedChanged);
        }

        var terminated = await marks.AddTerminationAsync(patronId, calendar.Today(), reason, cancellationToken);
        if (terminated != PatronMarkOutcome.Done)
        {
            return Failure(PatronMarkRules.ErrorOf(terminated));
        }

        if (reason != TerminationReason.DepositWithdrawn || owed <= 0m)
        {
            return Answer(TerminationPayment.None, paymentFailed: false);
        }

        return await accounts.PayAsync(patronId, owed, cancellationToken) == FinesGatewayOutcome.Done
            ? Answer(TerminationPayment.Recorded, paymentFailed: false)
            : Answer(TerminationPayment.NotConfirmed, paymentFailed: true);
    }

    private static TerminationReason? ReasonOf(string? reason) => reason switch
    {
        "deposit_withdrawn" => TerminationReason.DepositWithdrawn,
        "rules_broken" => TerminationReason.RulesBroken,
        _ => null,
    };

    /// <summary><c>patrons.loans_or_reservations</c> while the patron has a loan or a reservation, or the error of a read.</summary>
    private async Task<ApplicationErrorDefinition?> LoansOrReservationsAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        var loanList = await loans.ListPatronLoansAsync(patronId, cancellationToken);
        if (!loanList.IsListed)
        {
            return loanList.Outcome switch
            {
                ListPatronLoansOutcome.PatronNotFound => PatronErrorDefinitions.NotFound,
                ListPatronLoansOutcome.AuthenticationFailed => KohaErrorDefinitions.AuthenticationFailed,
                ListPatronLoansOutcome.InvalidResponse => KohaErrorDefinitions.InvalidResponse,
                ListPatronLoansOutcome.Unavailable => KohaErrorDefinitions.Unavailable,
                _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {loanList.Outcome}."),
            };
        }

        if (loanList.Loans.Count > 0)
        {
            return PatronErrorDefinitions.LoansOrReservations;
        }

        var reservationList = await reservations.ListPatronReservationsAsync(patronId, cancellationToken);
        if (!reservationList.IsListed)
        {
            return reservationList.Outcome switch
            {
                ListPatronReservationsOutcome.PatronNotFound => PatronErrorDefinitions.NotFound,
                ListPatronReservationsOutcome.AuthenticationFailed => KohaErrorDefinitions.AuthenticationFailed,
                ListPatronReservationsOutcome.InvalidResponse => KohaErrorDefinitions.InvalidResponse,
                ListPatronReservationsOutcome.Unavailable => KohaErrorDefinitions.Unavailable,
                _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {reservationList.Outcome}."),
            };
        }

        return reservationList.Reservations.Count > 0 ? PatronErrorDefinitions.LoansOrReservations : null;
    }

    private static ApplicationResult<TerminationResponse> Answer(TerminationPayment payment, bool paymentFailed) =>
        ApplicationResult<TerminationResponse>.Success(new TerminationResponse(payment, paymentFailed));

    private static ApplicationResult<TerminationResponse> Failure(ApplicationErrorDefinition definition, PatronId? patronId = null)
    {
        var metadata = new Dictionary<string, string>();
        if (definition == PatronErrorDefinitions.NotFound && patronId is not null)
        {
            metadata["id"] = patronId.ToString();
        }

        return ApplicationResult<TerminationResponse>.Failure(new ApplicationError(definition, Operation, metadata));
    }
}
