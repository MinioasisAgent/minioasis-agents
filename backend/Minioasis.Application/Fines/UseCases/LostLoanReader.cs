using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// Decides which of one patron's loans count as lost (brief 037, rule 4): a loan counts as lost when its copy's price is
/// above 0 and the amount of Koha's overdue fine of that loan whose book has not been returned is equal to or above the
/// price. The amount charged counts, not the amount still owed, which a payment lowers. The loans and the titles
/// operations share it, so that they agree. Nothing is written to Koha.
/// </summary>
public sealed class LostLoanReader(IPatronAccountGateway accounts)
{
    /// <summary>
    /// Returns the numbers of the loans in <paramref name="loans"/> that count as lost, or the error of the read. It reads
    /// the patron's unreturned fines once, and not at all when <paramref name="loans"/> is empty. Cancellation by the
    /// caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    /// <param name="loans">Koha's number of each loan, with its copy's price.</param>
    internal async Task<(IReadOnlySet<int>? Lost, ApplicationErrorDefinition? Error)> ReadAsync(
        PatronId patronId,
        IReadOnlyCollection<(int LoanId, decimal? Price)> loans,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patronId);
        ArgumentNullException.ThrowIfNull(loans);

        if (loans.Count == 0)
        {
            return (new HashSet<int>(), null);
        }

        var fines = await accounts.ListUnreturnedFinesAsync(patronId, cancellationToken);
        if (!fines.IsRead)
        {
            return (null, FinesRules.ErrorOf(fines.Outcome));
        }

        return (
            loans
                .Where(loan => loan.Price is > 0m and var price && fines.Value.Any(fine =>
                    fine.CheckoutId == loan.LoanId && FinesRules.Round(fine.Amount) >= price))
                .Select(loan => loan.LoanId)
                .ToHashSet(),
            null);
    }
}
