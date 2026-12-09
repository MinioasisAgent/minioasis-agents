using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Loans.Results;

/// <summary>
/// The gateway's answer to a read of a member's loans: every current loan when they were read, otherwise the outcome.
/// </summary>
public sealed class ListMemberLoansGatewayResult
{
    private ListMemberLoansGatewayResult(ListMemberLoansOutcome outcome, IReadOnlyList<CurrentLoan>? loans)
    {
        Outcome = outcome;
        Loans = loans;
    }

    public ListMemberLoansOutcome Outcome
    {
        get;
    }

    public IReadOnlyList<CurrentLoan>? Loans
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Loans))]
    public bool IsListed => Outcome == ListMemberLoansOutcome.Listed;

    public static ListMemberLoansGatewayResult Listed(IReadOnlyList<CurrentLoan> loans)
    {
        ArgumentNullException.ThrowIfNull(loans);
        return new ListMemberLoansGatewayResult(ListMemberLoansOutcome.Listed, loans);
    }

    public static ListMemberLoansGatewayResult Failed(ListMemberLoansOutcome outcome)
    {
        if (outcome == ListMemberLoansOutcome.Listed || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new ListMemberLoansGatewayResult(outcome, null);
    }
}
