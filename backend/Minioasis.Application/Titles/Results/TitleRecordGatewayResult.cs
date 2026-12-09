using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Titles.Results;

/// <summary>
/// The gateway's answer: the title's record when it was found, otherwise the outcome.
/// </summary>
public sealed class TitleRecordGatewayResult
{
    private TitleRecordGatewayResult(GetTitleOutcome outcome, TitleRecord? record)
    {
        Outcome = outcome;
        Record = record;
    }

    public GetTitleOutcome Outcome
    {
        get;
    }

    public TitleRecord? Record
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Record))]
    public bool IsFound => Outcome == GetTitleOutcome.Found;

    public static TitleRecordGatewayResult Found(TitleRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        return new TitleRecordGatewayResult(GetTitleOutcome.Found, record);
    }

    public static TitleRecordGatewayResult Failed(GetTitleOutcome outcome)
    {
        if (outcome == GetTitleOutcome.Found || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new TitleRecordGatewayResult(outcome, null);
    }
}
