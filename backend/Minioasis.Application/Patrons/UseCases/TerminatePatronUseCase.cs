using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Loans.Abstractions;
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
/// Terminates a patron (brief 030, rules 6 and 7, and decision 7). Every check is made before the first write: the
/// body, with the donated amount or the explanation that its reason needs; the patron, an earlier termination, loans
/// and reservations, unapplied credit as for a payment (brief 022, rule 3), the amount owed against the amount that
/// the dialog showed, in cents, and a donated amount against the deposit minus the amount owed. Then the attribute
/// <c>TERMINATED</c> is stored, and only after it, for "deposit withdrawn" or "deposit donated" and an amount owed
/// above 0, one payment of the whole amount owed. When the attribute fails, nothing is written; when the payment fails,
/// the patron stays terminated (part 5).
/// </summary>
public sealed class TerminatePatronUseCase(
    FinesPatronReader patrons,
    IListPatronCategoriesGateway categories,
    IListPatronLoansGateway loans,
    IListPatronReservationsGateway reservations,
    IPatronAccountGateway accounts,
    IPatronMarkGateway marks,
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
            || !TryReadDetail(reason, request, out var donated, out var explanation))
        {
            return Failure(RequestErrorDefinitions.InvalidRequest);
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
        var unappliedCredit = FinesRules.Round(account.UnappliedCredit);
        if (unappliedCredit > 0m)
        {
            return ApplicationResult<TerminationResponse>.Failure(new ApplicationError(
                FineErrorDefinitions.UnappliedCredit,
                new Dictionary<string, string> { ["amount"] = FinesRules.Format(unappliedCredit) }));
        }

        var owed = FinesRules.Round(account.Owed);
        if (owed != shownOwed)
        {
            return Failure(PatronErrorDefinitions.OwedChanged);
        }

        // Rule 6: answered 400 and not 409, because the dialog limits the amount and only a change of the deposit while
        // the dialog is open can cause it.
        if (donated is { } amount && amount > await DepositAsync(patron.PatronTypeId, cancellationToken) - owed)
        {
            return Failure(RequestErrorDefinitions.InvalidRequest);
        }

        await marks.AddTerminationAsync(patronId, calendar.Today(), reason, donated, explanation, cancellationToken);

        if (reason == TerminationReason.RulesBroken || owed <= 0m)
        {
            return Answer(TerminationPayment.None, paymentFailed: false);
        }

        try
        {
            await accounts.PayAsync(patronId, owed, cancellationToken);
        }
        catch (KohaFailedException)
        {
            // Part 5: the patron stays terminated, and the answer names the payment as the step that failed.
            return Answer(TerminationPayment.NotConfirmed, paymentFailed: true);
        }

        return Answer(TerminationPayment.Recorded, paymentFailed: false);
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

    /// <summary>The deposit of the patron type <paramref name="patronTypeId"/>, 0 when Koha holds none (rule 1).</summary>
    private async Task<int> DepositAsync(string? patronTypeId, CancellationToken cancellationToken)
    {
        var categoryList = await categories.ListPatronCategoriesAsync(cancellationToken);
        return categoryList
            .FirstOrDefault(category => string.Equals(category.Code, patronTypeId, StringComparison.Ordinal))
            ?.DepositOrZero ?? 0;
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

    private static ApplicationResult<TerminationResponse> Answer(TerminationPayment payment, bool paymentFailed) =>
        ApplicationResult<TerminationResponse>.Success(new TerminationResponse(payment, paymentFailed));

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
