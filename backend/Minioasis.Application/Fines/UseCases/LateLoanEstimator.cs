using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// Estimates the fines of the late loans of one patron category (brief 022, part 3, rule 7), limits each to the copy's
/// price (brief 031, rule 6), and decides whether each copy counts as lost (brief 031, rule 5). It reads the category's
/// fine rules, the system preference <c>FinesIncludeGracePeriod</c>, and the closed days once for all the loans. The
/// fines, the loans, and the titles operations share it, so that they agree.
/// </summary>
public sealed class LateLoanEstimator(IFineEstimateGateway estimates)
{
    /// <summary>
    /// Returns one estimate for each loan, in the order of <paramref name="loans"/>, or the error of the first read that
    /// failed. <paramref name="loans"/> holds at least one loan. Cancellation by the caller is thrown as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    internal async Task<(IReadOnlyList<LateLoanEstimate>? Estimates, ApplicationErrorDefinition? Error)> EstimateAsync(
        string categoryCode,
        IReadOnlyList<LateLoan> loans,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(categoryCode);
        ArgumentNullException.ThrowIfNull(loans);
        ArgumentOutOfRangeException.ThrowIfZero(loans.Count);

        var rules = await estimates.ReadFineRulesAsync(categoryCode, cancellationToken);
        if (!rules.IsRead)
        {
            return (null, FinesRules.ErrorOf(rules.Outcome));
        }

        var includeGrace = await estimates.ReadFinesIncludeGracePeriodAsync(cancellationToken);
        if (!includeGrace.IsRead)
        {
            return (null, FinesRules.ErrorOf(includeGrace.Outcome));
        }

        // One request covers every loan; Koha answers for at most 365 days, so older days are not checked.
        var to = loans.Max(loan => FineEstimateRules.Today(loan.DueAt, now));
        var earliestDue = loans.Min(loan => FineEstimateRules.DueDate(loan.DueAt));
        var from = earliestDue > to.AddDays(-FineEstimateRules.ClosedDaysRange)
            ? earliestDue
            : to.AddDays(-FineEstimateRules.ClosedDaysRange);
        var closed = await estimates.ListClosedDaysAsync(from, to, cancellationToken);
        if (!closed.IsRead)
        {
            return (null, FinesRules.ErrorOf(closed.Outcome));
        }

        return ([
            .. loans.Select(loan =>
            {
                var dueDate = FineEstimateRules.DueDate(loan.DueAt);
                var daysLate = FineEstimateRules.DaysLate(dueDate, FineEstimateRules.Today(loan.DueAt, now), closed.Value);
                return new LateLoanEstimate(
                    dueDate,
                    daysLate,
                    FineEstimateRules.Estimate(daysLate, rules.Value, includeGrace.Value, loan.Price),
                    FineEstimateRules.CountsAsLost(daysLate, rules.Value, includeGrace.Value, loan.Price));
            }),
        ], null);
    }
}
