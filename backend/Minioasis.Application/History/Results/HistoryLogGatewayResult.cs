using Minioasis.Application.History.Models;
using Minioasis.Application.Shared.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.History.Results;

/// <summary>
/// The gateway's answer to a read of the log: the number of all events that match and the events of the page when they
/// were read, otherwise the outcome.
/// </summary>
public sealed class HistoryLogGatewayResult
{
    private HistoryLogGatewayResult(ListOutcome outcome, int total, IReadOnlyList<LoggedEvent>? events)
    {
        Outcome = outcome;
        Total = total;
        Events = events;
    }

    public ListOutcome Outcome
    {
        get;
    }

    /// <summary>The number of all events that match, which can be more than the events returned.</summary>
    public int Total
    {
        get;
    }

    public IReadOnlyList<LoggedEvent>? Events
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Events))]
    public bool IsListed => Outcome == ListOutcome.Listed;

    public static HistoryLogGatewayResult Listed(int total, IReadOnlyList<LoggedEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentOutOfRangeException.ThrowIfLessThan(total, events.Count);
        return new HistoryLogGatewayResult(ListOutcome.Listed, total, events);
    }

    public static HistoryLogGatewayResult Failed(ListOutcome outcome)
    {
        if (outcome == ListOutcome.Listed || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new HistoryLogGatewayResult(outcome, 0, null);
    }
}
