using Minioasis.Application.Deposits.Errors;
using Minioasis.Application.Deposits.UseCases;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Notices.Abstractions;
using Minioasis.Application.Notices.Models;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Patrons.UseCases;

/// <summary>
/// Terminates a patron (brief 030, rules 6 and 7, and decision 7) and moves the whole deposit held (brief 060, rule 5).
/// Every check is made before the first write: the body, with the donated amount or the explanation that its reason
/// needs; the patron; unapplied credit as for a payment (brief 022, rule 3); an unfinished or unpaid deposit and an
/// earlier termination (brief 060, part 3); loans and reservations; and the deposit held and the amount owed against
/// the amounts that the dialog showed, in cents. Then the attribute <c>TERMINATED</c> is stored, then the entries of
/// the deposit, and last, unless rules were broken, one payment of what the patron owes above the deposit held. When
/// the attribute fails, nothing more is written; when a later write fails, the patron stays terminated, no further
/// write is made, and the answer names the step (part 5). Only a termination that made every write is announced to the
/// patron, with the deposit held, the amount owed, and the amount donated (brief 038, step 13).
/// </summary>
public sealed class TerminatePatronUseCase(
    FinesPatronReader patrons,
    IListPatronLoansGateway loans,
    IListPatronReservationsGateway reservations,
    IPatronAccountGateway accounts,
    DepositReader deposits,
    DepositWithdrawal withdrawal,
    IPatronMarkGateway marks,
    IPatronNoticeGateway notices,
    LibraryCalendar calendar) : IUseCase<TerminatePatronRequest, TerminationResponse>
{
    /// <summary>The most characters of an explanation, which leave room for the date and "rules" in Koha's 255 (decision 10).</summary>
    private const int MaxExplanationLength = 200;

    public async Task<ApplicationResult<TerminationResponse>> ExecuteAsync(
        TerminatePatronRequest request,
        CancellationToken cancellationToken)
    {
        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier);
        }

        TerminationReason? givenReason = request.Reason switch
        {
            "deposit_withdrawn" => TerminationReason.DepositWithdrawn,
            "deposit_donated" => TerminationReason.DepositDonated,
            "rules_broken" => TerminationReason.RulesBroken,
            _ => null,
        };
        if (givenReason is not { } reason
            || request.Owed is not (>= 0m and var shownOwed)
            || FinesRules.Round(shownOwed) != shownOwed
            || request.Held is not (>= 0m and var shownHeld)
            || FinesRules.Round(shownHeld) != shownHeld
            || !TryReadDetail(reason, request, out var donated, out var explanation)
            || donated > shownHeld - shownOwed)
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
        if (unappliedCredit > 0m)
        {
            return ApplicationResult<TerminationResponse>.Failure(new ApplicationError(
                FineErrorDefinitions.UnappliedCredit,
                new Dictionary<string, string> { ["amount"] = FinesRules.Format(unappliedCredit) }));
        }

        var deposit = await deposits.ReadAsync(patronId, cancellationToken);
        if (deposit.Refusal(patron!.Termination is not null) is { } refusal)
        {
            return Failure(refusal);
        }

        if (await LoansOrReservationsAsync(patronId, cancellationToken) is { } busy)
        {
            return Failure(busy, patronId);
        }

        var held = deposit.Held;
        if (held != shownHeld)
        {
            return Failure(DepositErrorDefinitions.Changed);
        }

        var owed = FinesRules.Round(account.Owed);
        if (owed != shownOwed)
        {
            return Failure(PatronErrorDefinitions.OwedChanged);
        }

        var today = calendar.Today();
        await marks.AddTerminationAsync(patronId, today, reason, donated, explanation, cancellationToken);

        // Rule 5 of brief 060: the patron pays only what the deposit held does not cover, and nothing after broken rules.
        var rest = reason == TerminationReason.RulesBroken ? 0m : Math.Max(owed - held, 0m);
        var payment = rest > 0m ? TerminationPayment.NotConfirmed : TerminationPayment.None;
        if (held > 0m)
        {
            try
            {
                await withdrawal.CloseAsync(patronId, new PatronTermination(today, reason, explanation, donated), held, account.OwedCharges, cancellationToken);
            }
            catch (KohaFailedException)
            {
                return Answer(payment, MoneyStep.Deposit);
            }
        }

        if (rest > 0m)
        {
            try
            {
                // Koha passes over a named charge that the deposit has already settled (test Koha, 26.11, 2026-12-31).
                await accounts.PayChargesAsync(patronId, rest, [.. account.OwedCharges.Select(charge => charge.Id)], cancellationToken);
            }
            catch (KohaFailedException)
            {
                return Answer(payment, MoneyStep.Payment);
            }

            payment = TerminationPayment.Recorded;
        }

        notices.Send([new PatronNotice.MembershipEnded(patronId, patron.CardNumber, reason, held, owed, donated)]);
        return Answer(payment, stoppedAt: null);
    }

    /// <summary>
    /// Rule 6: reads the donated amount that "deposit donated" needs, 0.01 or more with at most two decimal places, and
    /// the explanation that "rules broken" needs, as <see cref="StoredExplanation"/> gives it. Returns false when one
    /// is missing or invalid, or when a donated amount or an explanation is given for another reason.
    /// </summary>
    private static bool TryReadDetail(
        TerminationReason reason,
        TerminatePatronRequest request,
        out decimal? donated,
        out string? explanation)
    {
        donated = null;
        explanation = null;
        switch (reason)
        {
            case TerminationReason.DepositDonated:
                if (request.Explanation is not null
                    || request.Donated is not (>= 0.01m and var amount)
                    || FinesRules.Round(amount) != amount)
                {
                    return false;
                }

                donated = amount;
                return true;
            case TerminationReason.RulesBroken:
                explanation = StoredExplanation(request.Explanation);
                return request.Donated is null && explanation is not null;
            default:
                return request.Donated is null && request.Explanation is null;
        }
    }

    /// <summary>
    /// Rule 6: the explanation as it is stored, trimmed and with every line break replaced by a space, or <c>null</c>
    /// when it is missing, or empty or longer than 200 characters after trimming.
    /// </summary>
    private static string? StoredExplanation(string? text)
    {
        var stored = text?.Trim().ReplaceLineEndings(" ");
        return stored is { Length: >= 1 and <= MaxExplanationLength } ? stored : null;
    }

    /// <summary><c>patrons.loans_or_reservations</c> while the patron has a loan or a reservation, or "not found".</summary>
    private async Task<ApplicationErrorDefinition?> LoansOrReservationsAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        var loanList = await loans.ListPatronLoansAsync(patronId, cancellationToken);
        if (loanList is null)
        {
            return PatronErrorDefinitions.NotFound;
        }

        if (loanList.Count > 0)
        {
            return PatronErrorDefinitions.LoansOrReservations;
        }

        var reservationList = await reservations.ListPatronReservationsAsync(patronId, cancellationToken);
        if (reservationList is null)
        {
            return PatronErrorDefinitions.NotFound;
        }

        return reservationList.Count > 0 ? PatronErrorDefinitions.LoansOrReservations : null;
    }

    private static ApplicationResult<TerminationResponse> Answer(TerminationPayment payment, MoneyStep? stoppedAt) =>
        ApplicationResult<TerminationResponse>.Success(new TerminationResponse(payment, stoppedAt));

    private static ApplicationResult<TerminationResponse> Failure(ApplicationErrorDefinition definition, PatronId? patronId = null)
    {
        var metadata = new Dictionary<string, string>();
        if (definition == PatronErrorDefinitions.NotFound && patronId is not null)
        {
            metadata["id"] = patronId.ToString();
        }

        return ApplicationResult<TerminationResponse>.Failure(new ApplicationError(definition, metadata));
    }
}
