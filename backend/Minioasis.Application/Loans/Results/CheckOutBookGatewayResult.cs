using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Loans.Results;

/// <summary>
/// The gateway's answer to a loan: the new loan when the book was checked out, otherwise the outcome. A refusal for another
/// reason (<see cref="CheckOutBookOutcome.Refused"/>) also carries the library system's reasons.
/// </summary>
public sealed class CheckOutBookGatewayResult
{
    private CheckOutBookGatewayResult(CheckOutBookOutcome outcome, CurrentLoan? loan, IReadOnlyList<string> reasons)
    {
        Outcome = outcome;
        Loan = loan;
        Reasons = reasons;
    }

    public CheckOutBookOutcome Outcome
    {
        get;
    }

    public CurrentLoan? Loan
    {
        get;
    }

    /// <summary>
    /// The codes with which the library system refused the loan, sorted, for <see cref="CheckOutBookOutcome.Refused"/>;
    /// empty when it named none, and for every other outcome.
    /// </summary>
    public IReadOnlyList<string> Reasons
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Loan))]
    public bool IsCheckedOut => Outcome == CheckOutBookOutcome.CheckedOut;

    public static CheckOutBookGatewayResult CheckedOut(CurrentLoan loan)
    {
        ArgumentNullException.ThrowIfNull(loan);
        return new CheckOutBookGatewayResult(CheckOutBookOutcome.CheckedOut, loan, []);
    }

    /// <summary>A refusal for a reason that no other outcome names, with the reasons; they may be empty.</summary>
    public static CheckOutBookGatewayResult Refused(IReadOnlyList<string> reasons)
    {
        ArgumentNullException.ThrowIfNull(reasons);
        return new CheckOutBookGatewayResult(CheckOutBookOutcome.Refused, null, reasons);
    }

    public static CheckOutBookGatewayResult Failed(CheckOutBookOutcome outcome)
    {
        if (outcome is CheckOutBookOutcome.CheckedOut or CheckOutBookOutcome.Refused || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome other than Refused.");
        }

        return new CheckOutBookGatewayResult(outcome, null, []);
    }
}
