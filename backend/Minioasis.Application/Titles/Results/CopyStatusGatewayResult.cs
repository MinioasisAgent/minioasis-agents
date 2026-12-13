using Minioasis.Application.Titles.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Titles.Results;

/// <summary>
/// The gateway's answer to the read of a copy's status (brief 031, part 3): the library system's status codes of the
/// copy when the title has it, otherwise the outcome.
/// </summary>
public sealed class CopyStatusGatewayResult
{
    private CopyStatusGatewayResult(ReadCopyOutcome outcome, IReadOnlyList<string>? status)
    {
        Outcome = outcome;
        Status = status;
    }

    public ReadCopyOutcome Outcome
    {
        get;
    }

    /// <summary>The copy's status codes, such as <c>checked_out</c> and <c>lost</c>, when the copy was found.</summary>
    public IReadOnlyList<string>? Status
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Status))]
    public bool IsFound => Outcome == ReadCopyOutcome.Found;

    public static CopyStatusGatewayResult Found(IReadOnlyList<string> status)
    {
        ArgumentNullException.ThrowIfNull(status);
        return new CopyStatusGatewayResult(ReadCopyOutcome.Found, status);
    }

    public static CopyStatusGatewayResult Failed(ReadCopyOutcome outcome)
    {
        if (outcome == ReadCopyOutcome.Found || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new CopyStatusGatewayResult(outcome, null);
    }
}
