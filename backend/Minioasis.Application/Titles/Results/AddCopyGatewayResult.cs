using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Titles.Results;

/// <summary>
/// The gateway's answer: the new copy when it was created, otherwise the outcome.
/// </summary>
public sealed class AddCopyGatewayResult
{
    private AddCopyGatewayResult(AddCopyOutcome outcome, StoredCopy? copy)
    {
        Outcome = outcome;
        Copy = copy;
    }

    public AddCopyOutcome Outcome
    {
        get;
    }

    public StoredCopy? Copy
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Copy))]
    public bool IsAdded => Outcome == AddCopyOutcome.Added;

    public static AddCopyGatewayResult Added(StoredCopy copy)
    {
        ArgumentNullException.ThrowIfNull(copy);
        return new AddCopyGatewayResult(AddCopyOutcome.Added, copy);
    }

    public static AddCopyGatewayResult Failed(AddCopyOutcome outcome)
    {
        if (outcome == AddCopyOutcome.Added || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new AddCopyGatewayResult(outcome, null);
    }
}
