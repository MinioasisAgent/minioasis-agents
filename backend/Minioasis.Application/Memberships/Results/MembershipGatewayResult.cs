using Minioasis.Application.Memberships.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Memberships.Results;

/// <summary>
/// The answer of a membership gateway call that returns a value: the value when the call succeeded, otherwise the
/// outcome.
/// </summary>
public sealed class MembershipGatewayResult<TValue>
    where TValue : notnull
{
    private MembershipGatewayResult(MembershipGatewayOutcome outcome, TValue? value)
    {
        Outcome = outcome;
        Value = value;
    }

    public MembershipGatewayOutcome Outcome
    {
        get;
    }

    public TValue? Value
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Value))]
    public bool IsDone => Outcome == MembershipGatewayOutcome.Done;

    public static MembershipGatewayResult<TValue> Done(TValue value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new MembershipGatewayResult<TValue>(MembershipGatewayOutcome.Done, value);
    }

    public static MembershipGatewayResult<TValue> Failed(MembershipGatewayOutcome outcome)
    {
        if (outcome == MembershipGatewayOutcome.Done || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new MembershipGatewayResult<TValue>(outcome, default);
    }
}
