using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// The fine so far of a patron's late books not yet returned (brief 036, rule 1): the total of the estimates that
/// <c>getPatronFines</c> shows for the loans due before today, from the same <see cref="LateLoanEstimator"/>. It is
/// computed when the request arrives and stored nowhere (rule 4). The fine rules, the system preference, and the closed
/// days are read only when a loan is late.
/// </summary>
public sealed class LateFinesSoFarReader(
    IListPatronLoansGateway loans,
    IListLateLoansGateway lateLoans,
    LateLoanEstimator estimator,
    LibraryCalendar calendar,
    TimeProvider timeProvider)
{
    private static readonly IReadOnlyDictionary<PatronId, decimal> None = new Dictionary<PatronId, decimal>();

    /// <summary>
    /// The amount for one patron, from the patron's current loans as <c>getPatronFines</c> reads them, or the error of a
    /// read that failed: <c>patrons.not_found</c> when the library system no longer holds the patron. Cancellation by the
    /// caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    /// <param name="categoryCode">The patron's category, whose fine rules apply.</param>
    internal async Task<(decimal? Amount, ApplicationErrorDefinition? Error)> OfPatronAsync(
        PatronId patronId,
        string? categoryCode,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);

        var loanList = await loans.ListPatronLoansAsync(patronId, cancellationToken);
        if (!loanList.IsListed)
        {
            return (null, loanList.Outcome switch
            {
                ListPatronLoansOutcome.PatronNotFound => PatronErrorDefinitions.NotFound,
                ListPatronLoansOutcome.AuthenticationFailed => KohaErrorDefinitions.AuthenticationFailed,
                ListPatronLoansOutcome.InvalidResponse => KohaErrorDefinitions.InvalidResponse,
                ListPatronLoansOutcome.Unavailable => KohaErrorDefinitions.Unavailable,
                _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {loanList.Outcome}."),
            });
        }

        var now = timeProvider.GetUtcNow();
        List<LateLoan> late = [.. loanList.Loans
            .Where(loan => FineEstimateRules.IsLate(loan.DueAt, now))
            .Select(loan => new LateLoan(loan.DueAt, loan.Price))];
        if (late.Count == 0)
        {
            return (0m, null);
        }

        // Koha always holds a patron's category; a record without one cannot be estimated.
        if (categoryCode is null)
        {
            return (null, KohaErrorDefinitions.InvalidResponse);
        }

        var (estimates, error) = await estimator.EstimateAsync(categoryCode, late, now, cancellationToken);
        return error is null ? (Total(estimates!), null) : (null, error);
    }

    /// <summary>
    /// The amounts for the patrons of one page of the Patrons list, from one read of their loans due before the start of
    /// today, the fine rules of each of their categories, and the closed days once (brief 036, part 3). A patron
    /// without a late loan is left out of the answer, which means 0. Returns the error of a read that failed.
    /// Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    internal async Task<(IReadOnlyDictionary<PatronId, decimal>? Amounts, ApplicationErrorDefinition? Error)> OfPatronsAsync(
        IReadOnlyList<(PatronId PatronId, string CategoryCode)> patrons,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patrons);
        if (patrons.Count == 0)
        {
            return (None, null);
        }

        var read = await lateLoans.ListLateLoansAsync(
            [.. patrons.Select(patron => patron.PatronId).Distinct()],
            calendar.StartOf(calendar.Today()),
            cancellationToken);
        if (!read.IsRead)
        {
            return (null, FinesRules.ErrorOf(read.Outcome));
        }

        // Koha's filter only narrows the read; the loans that count are those of rule 1, as getPatronFines decides.
        var now = timeProvider.GetUtcNow();
        var categories = new Dictionary<PatronId, string>();
        foreach (var (patronId, categoryCode) in patrons)
        {
            categories.TryAdd(patronId, categoryCode);
        }

        List<(PatronId PatronId, string CategoryCode, IReadOnlyList<LateLoan> Loans)> groups =
        [
            .. read.Value
                .Where(entry => categories.ContainsKey(entry.PatronId) && FineEstimateRules.IsLate(entry.Loan.DueAt, now))
                .GroupBy(entry => entry.PatronId)
                .Select(group => (group.Key, categories[group.Key], (IReadOnlyList<LateLoan>)[.. group.Select(entry => entry.Loan)])),
        ];
        if (groups.Count == 0)
        {
            return (None, null);
        }

        var (estimates, error) = await estimator.EstimateAsync(
            [.. groups.Select(group => (group.CategoryCode, group.Loans))],
            now,
            cancellationToken);
        if (error is not null)
        {
            return (null, error);
        }

        return (groups.Zip(estimates!).ToDictionary(pair => pair.First.PatronId, pair => Total(pair.Second)), null);
    }

    /// <summary>The total of the estimates, rounded as the total of <c>getPatronFines</c> is.</summary>
    private static decimal Total(IEnumerable<LateLoanEstimate> estimates) =>
        FinesRules.Round(estimates.Sum(estimate => estimate.EstimatedFine));
}
