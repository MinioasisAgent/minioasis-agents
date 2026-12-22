using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// Decides which of one patron's loans count as lost (brief 051, rule 4): a loan counts as lost when the amount of
/// Koha's overdue fine of that loan whose book has not been returned is equal to or above the loan's limit. The limit
/// is the fine cap that Koha holds for the patron's type when it is above 0, and otherwise the copy's price when it is
/// above 0; a loan for which neither is above 0 does not count as lost. The amount
/// charged counts, not the amount still owed, which a payment lowers. The loans and the titles operations share it, so
/// that they agree. Nothing is written to Koha.
/// </summary>
public sealed class LostLoanReader(IPatronAccountGateway accounts, IListPatronTypeLimitsGateway patronTypeRules)
{
    /// <summary>
    /// Returns the fine cap that Koha holds for each patron type that has one (brief 051, rule 3), keyed by the type's
    /// code, from one read of the circulation rules. A failure of Koha is thrown as
    /// <see cref="Shared.Errors.KohaFailedException"/>, and cancellation by the caller as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    internal async Task<IReadOnlyDictionary<string, decimal>> ReadFineCapsAsync(CancellationToken cancellationToken)
    {
        var caps = new Dictionary<string, decimal>(StringComparer.Ordinal);
        foreach (var entry in await patronTypeRules.ListPatronTypeLimitsAsync(cancellationToken))
        {
            if (entry.Limits.FineCap is { } fineCap)
            {
                caps.TryAdd(entry.Code, fineCap);
            }
        }

        return caps;
    }

    /// <summary>
    /// Returns the numbers of the loans in <paramref name="loans"/> that count as lost. It reads the patron's
    /// unreturned fines once, and not at all when no loan has a limit. Cancellation by the caller is thrown as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    /// <param name="fineCap">The fine cap that Koha holds for the patron's type, or null when it holds none.</param>
    /// <param name="loans">Koha's number of each loan, with its copy's price.</param>
    internal async Task<IReadOnlySet<int>> ReadAsync(
        PatronId patronId,
        decimal? fineCap,
        IReadOnlyCollection<(int LoanId, decimal? Price)> loans,
        CancellationToken cancellationToken)
    {
        var limited = loans
            .Select(loan => (loan.LoanId, Limit: LimitOf(loan.Price, fineCap)))
            .Where(loan => loan.Limit is not null)
            .ToList();
        if (limited.Count == 0)
        {
            return new HashSet<int>();
        }

        var fines = await accounts.ListUnreturnedFinesAsync(patronId, cancellationToken);
        return limited
            .Where(loan => fines.Any(fine =>
                fine.CheckoutId == loan.LoanId && FinesRules.Round(fine.Amount) >= loan.Limit))
            .Select(loan => loan.LoanId)
            .ToHashSet();
    }

    /// <summary>
    /// The fine cap when it is above 0, otherwise the price when it is above 0, or null when neither is (brief 051, rule
    /// 4, and decision 7: a type with a cap has no price limit).
    /// </summary>
    private static decimal? LimitOf(decimal? price, decimal? fineCap) => fineCap switch
    {
        > 0m => fineCap,
        _ => price is > 0m ? price : null,
    };
}
