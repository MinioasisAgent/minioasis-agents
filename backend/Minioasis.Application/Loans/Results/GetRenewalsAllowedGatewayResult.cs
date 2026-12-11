using Minioasis.Application.Loans.Outcomes;

namespace Minioasis.Application.Loans.Results;

/// <summary>
/// The gateway's answer to a read of a patron type's renewals: the number when it was read, which is <c>null</c> when
/// the library system holds no usable number, otherwise the outcome.
/// </summary>
public sealed class GetRenewalsAllowedGatewayResult
{
    private GetRenewalsAllowedGatewayResult(GetRenewalsAllowedOutcome outcome, int? renewalsAllowed)
    {
        Outcome = outcome;
        RenewalsAllowed = renewalsAllowed;
    }

    public GetRenewalsAllowedOutcome Outcome
    {
        get;
    }

    /// <summary>The number of renewals, 0 or more, or <c>null</c>; always <c>null</c> when the read failed.</summary>
    public int? RenewalsAllowed
    {
        get;
    }

    public bool IsRead => Outcome == GetRenewalsAllowedOutcome.Read;

    public static GetRenewalsAllowedGatewayResult Read(int? renewalsAllowed)
    {
        if (renewalsAllowed < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(renewalsAllowed), renewalsAllowed, "The number of renewals cannot be negative.");
        }

        return new GetRenewalsAllowedGatewayResult(GetRenewalsAllowedOutcome.Read, renewalsAllowed);
    }

    public static GetRenewalsAllowedGatewayResult Failed(GetRenewalsAllowedOutcome outcome)
    {
        if (outcome == GetRenewalsAllowedOutcome.Read || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new GetRenewalsAllowedGatewayResult(outcome, null);
    }
}
