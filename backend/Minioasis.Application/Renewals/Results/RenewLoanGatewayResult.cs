using Minioasis.Application.Renewals.Models;
using Minioasis.Application.Renewals.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Renewals.Results;

/// <summary>
/// The gateway's answer to a renewal: the renewed loan's due date-time and count when it was renewed, otherwise the
/// outcome. A refusal for another reason (<see cref="RenewLoanOutcome.Refused"/>) also carries the library system's code.
/// </summary>
public sealed class RenewLoanGatewayResult
{
    private RenewLoanGatewayResult(RenewLoanOutcome outcome, RenewedLoan? loan, string? reason)
    {
        Outcome = outcome;
        Loan = loan;
        Reason = reason;
    }

    public RenewLoanOutcome Outcome
    {
        get;
    }

    public RenewedLoan? Loan
    {
        get;
    }

    /// <summary>The code with which the library system refused, for <see cref="RenewLoanOutcome.Refused"/>; otherwise <c>null</c>.</summary>
    public string? Reason
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Loan))]
    public bool IsRenewed => Outcome == RenewLoanOutcome.Renewed;

    public static RenewLoanGatewayResult Renewed(RenewedLoan loan)
    {
        ArgumentNullException.ThrowIfNull(loan);
        return new RenewLoanGatewayResult(RenewLoanOutcome.Renewed, loan, null);
    }

    /// <summary>A refusal for a reason that no other outcome names, with the library system's code.</summary>
    public static RenewLoanGatewayResult Refused(string reason)
    {
        ArgumentException.ThrowIfNullOrEmpty(reason);
        return new RenewLoanGatewayResult(RenewLoanOutcome.Refused, null, reason);
    }

    public static RenewLoanGatewayResult Failed(RenewLoanOutcome outcome)
    {
        if (outcome is RenewLoanOutcome.Renewed or RenewLoanOutcome.Refused || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome other than Refused.");
        }

        return new RenewLoanGatewayResult(outcome, null, null);
    }
}
