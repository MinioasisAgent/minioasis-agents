using Minioasis.Application.Returns.Models;
using Minioasis.Application.Returns.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Returns.Results;

/// <summary>
/// The gateway's answer to a read of the recent returns: the returned loans when they were read, otherwise the outcome.
/// </summary>
public sealed class ListRecentReturnsGatewayResult
{
    private ListRecentReturnsGatewayResult(ListRecentReturnsOutcome outcome, IReadOnlyList<ReturnedLoan>? loans)
    {
        Outcome = outcome;
        Loans = loans;
    }

    public ListRecentReturnsOutcome Outcome
    {
        get;
    }

    public IReadOnlyList<ReturnedLoan>? Loans
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Loans))]
    public bool IsListed => Outcome == ListRecentReturnsOutcome.Listed;

    public static ListRecentReturnsGatewayResult Listed(IReadOnlyList<ReturnedLoan> loans)
    {
        ArgumentNullException.ThrowIfNull(loans);
        return new ListRecentReturnsGatewayResult(ListRecentReturnsOutcome.Listed, loans);
    }

    public static ListRecentReturnsGatewayResult Failed(ListRecentReturnsOutcome outcome)
    {
        if (outcome == ListRecentReturnsOutcome.Listed || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new ListRecentReturnsGatewayResult(outcome, null);
    }
}
