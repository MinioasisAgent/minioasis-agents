using Minioasis.Application.Covers.Outcomes;

namespace Minioasis.Application.Covers.Results;

/// <summary>
/// The gateway's answer to a read: the stored bytes when the image was found, otherwise the outcome.
/// </summary>
public sealed class ReadCoverGatewayResult
{
    private ReadCoverGatewayResult(CoverReadOutcome outcome, ReadOnlyMemory<byte> content)
    {
        Outcome = outcome;
        Content = content;
    }

    public CoverReadOutcome Outcome
    {
        get;
    }

    /// <summary>The stored bytes; empty unless <see cref="IsFound"/>.</summary>
    public ReadOnlyMemory<byte> Content
    {
        get;
    }

    public bool IsFound => Outcome == CoverReadOutcome.Found;

    public static ReadCoverGatewayResult Found(ReadOnlyMemory<byte> content) => new(CoverReadOutcome.Found, content);

    public static ReadCoverGatewayResult Failed(CoverReadOutcome outcome)
    {
        if (outcome == CoverReadOutcome.Found || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new ReadCoverGatewayResult(outcome, ReadOnlyMemory<byte>.Empty);
    }
}
