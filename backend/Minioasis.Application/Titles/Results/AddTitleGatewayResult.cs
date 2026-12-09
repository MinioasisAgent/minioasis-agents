using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Titles.Results;

/// <summary>
/// The gateway's answer: the number of the new title when it was created, otherwise the outcome.
/// </summary>
public sealed class AddTitleGatewayResult
{
    private AddTitleGatewayResult(AddTitleOutcome outcome, TitleId? titleId)
    {
        Outcome = outcome;
        TitleId = titleId;
    }

    public AddTitleOutcome Outcome
    {
        get;
    }

    public TitleId? TitleId
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(TitleId))]
    public bool IsAdded => Outcome == AddTitleOutcome.Added;

    public static AddTitleGatewayResult Added(TitleId titleId)
    {
        ArgumentNullException.ThrowIfNull(titleId);
        return new AddTitleGatewayResult(AddTitleOutcome.Added, titleId);
    }

    public static AddTitleGatewayResult Failed(AddTitleOutcome outcome)
    {
        if (outcome == AddTitleOutcome.Added || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new AddTitleGatewayResult(outcome, null);
    }
}
