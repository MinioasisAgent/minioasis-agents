namespace Minioasis.Application.Shared.Files;

/// <summary>
/// The gateway's answer to a read: the stored bytes when the file was found, otherwise the outcome.
/// </summary>
public sealed class ReadFileGatewayResult
{
    private ReadFileGatewayResult(FileReadOutcome outcome, ReadOnlyMemory<byte> content)
    {
        Outcome = outcome;
        Content = content;
    }

    public FileReadOutcome Outcome
    {
        get;
    }

    /// <summary>The stored bytes; empty unless <see cref="IsFound"/>.</summary>
    public ReadOnlyMemory<byte> Content
    {
        get;
    }

    public bool IsFound => Outcome == FileReadOutcome.Found;

    public static ReadFileGatewayResult Found(ReadOnlyMemory<byte> content) => new(FileReadOutcome.Found, content);

    public static ReadFileGatewayResult Failed(FileReadOutcome outcome)
    {
        if (outcome == FileReadOutcome.Found || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new ReadFileGatewayResult(outcome, ReadOnlyMemory<byte>.Empty);
    }
}
