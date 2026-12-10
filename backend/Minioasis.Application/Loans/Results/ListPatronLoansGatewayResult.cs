using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Loans.Results;

/// <summary>
/// The gateway's answer to a read of a patron's loans: every current loan when they were read, otherwise the outcome.
/// </summary>
public sealed class ListPatronLoansGatewayResult
{
    private ListPatronLoansGatewayResult(ListPatronLoansOutcome outcome, IReadOnlyList<CurrentLoan>? loans)
    {
        Outcome = outcome;
        Loans = loans;
    }

    public ListPatronLoansOutcome Outcome
    {
        get;
    }

    public IReadOnlyList<CurrentLoan>? Loans
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Loans))]
    public bool IsListed => Outcome == ListPatronLoansOutcome.Listed;

    public static ListPatronLoansGatewayResult Listed(IReadOnlyList<CurrentLoan> loans)
    {
        ArgumentNullException.ThrowIfNull(loans);
        return new ListPatronLoansGatewayResult(ListPatronLoansOutcome.Listed, loans);
    }

    public static ListPatronLoansGatewayResult Failed(ListPatronLoansOutcome outcome)
    {
        if (outcome == ListPatronLoansOutcome.Listed || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new ListPatronLoansGatewayResult(outcome, null);
    }
}
