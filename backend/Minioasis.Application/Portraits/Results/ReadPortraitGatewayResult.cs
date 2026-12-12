using Minioasis.Application.Portraits.Outcomes;

namespace Minioasis.Application.Portraits.Results;

/// <summary>
/// The gateway's answer to a read: the stored bytes when the image was found, otherwise the outcome.
/// </summary>
public sealed class ReadPortraitGatewayResult
{
    private ReadPortraitGatewayResult(PortraitReadOutcome outcome, ReadOnlyMemory<byte> content)
    {
        Outcome = outcome;
        Content = content;
    }

    public PortraitReadOutcome Outcome
    {
        get;
    }

    /// <summary>The stored bytes; empty unless <see cref="IsFound"/>.</summary>
    public ReadOnlyMemory<byte> Content
    {
        get;
    }

    public bool IsFound => Outcome == PortraitReadOutcome.Found;

    public static ReadPortraitGatewayResult Found(ReadOnlyMemory<byte> content) =>
        new(PortraitReadOutcome.Found, content);

    public static ReadPortraitGatewayResult Failed(PortraitReadOutcome outcome)
    {
        if (outcome == PortraitReadOutcome.Found || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new ReadPortraitGatewayResult(outcome, ReadOnlyMemory<byte>.Empty);
    }
}
