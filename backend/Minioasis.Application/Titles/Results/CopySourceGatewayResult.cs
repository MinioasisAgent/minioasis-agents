using Minioasis.Application.Titles.Outcomes;

namespace Minioasis.Application.Titles.Results;

/// <summary>
/// The gateway's answer to the read of a copy before it is saved: the source that the copy holds now, which may be
/// none, when the copy was found, otherwise the outcome.
/// </summary>
public sealed class CopySourceGatewayResult
{
    private CopySourceGatewayResult(ReadCopyOutcome outcome, string? source)
    {
        Outcome = outcome;
        Source = source;
    }

    public ReadCopyOutcome Outcome
    {
        get;
    }

    /// <summary>The copy's source as the library system holds it, or <c>null</c> when it has none or was not found.</summary>
    public string? Source
    {
        get;
    }

    public bool IsFound => Outcome == ReadCopyOutcome.Found;

    public static CopySourceGatewayResult Found(string? source) => new(ReadCopyOutcome.Found, source);

    public static CopySourceGatewayResult Failed(ReadCopyOutcome outcome)
    {
        if (outcome == ReadCopyOutcome.Found || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new CopySourceGatewayResult(outcome, null);
    }
}
