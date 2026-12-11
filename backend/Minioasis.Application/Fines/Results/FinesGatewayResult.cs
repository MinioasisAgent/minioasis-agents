using Minioasis.Application.Fines.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Fines.Results;

/// <summary>
/// The answer of a fines gateway's read: the value when it was read, otherwise the outcome.
/// </summary>
public sealed class FinesGatewayResult<TValue>
    where TValue : notnull
{
    private FinesGatewayResult(FinesGatewayOutcome outcome, TValue? value)
    {
        Outcome = outcome;
        Value = value;
    }

    public FinesGatewayOutcome Outcome
    {
        get;
    }

    public TValue? Value
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Value))]
    public bool IsRead => Outcome == FinesGatewayOutcome.Done;

    public static FinesGatewayResult<TValue> Read(TValue value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new FinesGatewayResult<TValue>(FinesGatewayOutcome.Done, value);
    }

    public static FinesGatewayResult<TValue> Failed(FinesGatewayOutcome outcome)
    {
        if (outcome == FinesGatewayOutcome.Done || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new FinesGatewayResult<TValue>(outcome, default);
    }
}
