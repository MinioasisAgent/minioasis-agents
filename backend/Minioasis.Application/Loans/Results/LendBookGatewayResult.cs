using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Loans.Results;

/// <summary>
/// The gateway's answer to a loan: the new loan when the book was lent, otherwise the outcome. A refusal for another
/// reason (<see cref="LendBookOutcome.Refused"/>) also carries the library system's reasons.
/// </summary>
public sealed class LendBookGatewayResult
{
    private LendBookGatewayResult(LendBookOutcome outcome, CurrentLoan? loan, IReadOnlyList<string> reasons)
    {
        Outcome = outcome;
        Loan = loan;
        Reasons = reasons;
    }

    public LendBookOutcome Outcome
    {
        get;
    }

    public CurrentLoan? Loan
    {
        get;
    }

    /// <summary>
    /// The codes with which the library system refused the loan, sorted, for <see cref="LendBookOutcome.Refused"/>;
    /// empty when it named none, and for every other outcome.
    /// </summary>
    public IReadOnlyList<string> Reasons
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Loan))]
    public bool IsLent => Outcome == LendBookOutcome.Lent;

    public static LendBookGatewayResult Lent(CurrentLoan loan)
    {
        ArgumentNullException.ThrowIfNull(loan);
        return new LendBookGatewayResult(LendBookOutcome.Lent, loan, []);
    }

    /// <summary>A refusal for a reason that no other outcome names, with the reasons; they may be empty.</summary>
    public static LendBookGatewayResult Refused(IReadOnlyList<string> reasons)
    {
        ArgumentNullException.ThrowIfNull(reasons);
        return new LendBookGatewayResult(LendBookOutcome.Refused, null, reasons);
    }

    public static LendBookGatewayResult Failed(LendBookOutcome outcome)
    {
        if (outcome is LendBookOutcome.Lent or LendBookOutcome.Refused || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome other than Refused.");
        }

        return new LendBookGatewayResult(outcome, null, []);
    }
}
