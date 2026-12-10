using Minioasis.Application.Returns.Models;
using Minioasis.Application.Returns.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Returns.Results;

/// <summary>
/// The gateway's answer to a read of the recent returns: the number of all returned loans and the returned loans of
/// the page when they were read, otherwise the outcome.
/// </summary>
public sealed class ListRecentReturnsGatewayResult
{
    private ListRecentReturnsGatewayResult(ListRecentReturnsOutcome outcome, int total, IReadOnlyList<ReturnedLoan>? loans)
    {
        Outcome = outcome;
        Total = total;
        Loans = loans;
    }

    public ListRecentReturnsOutcome Outcome
    {
        get;
    }

    /// <summary>The number of all returned loans, which can be more than the loans returned.</summary>
    public int Total
    {
        get;
    }

    public IReadOnlyList<ReturnedLoan>? Loans
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Loans))]
    public bool IsListed => Outcome == ListRecentReturnsOutcome.Listed;

    public static ListRecentReturnsGatewayResult Listed(int total, IReadOnlyList<ReturnedLoan> loans)
    {
        ArgumentNullException.ThrowIfNull(loans);
        ArgumentOutOfRangeException.ThrowIfLessThan(total, loans.Count);
        return new ListRecentReturnsGatewayResult(ListRecentReturnsOutcome.Listed, total, loans);
    }

    public static ListRecentReturnsGatewayResult Failed(ListRecentReturnsOutcome outcome)
    {
        if (outcome == ListRecentReturnsOutcome.Listed || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new ListRecentReturnsGatewayResult(outcome, 0, null);
    }
}
