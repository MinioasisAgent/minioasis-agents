using Minioasis.Application.Members.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Members.Results;

/// <summary>
/// The answer of a gateway that reads a list: the entries when they were read, otherwise the outcome.
/// </summary>
public sealed class ListGatewayResult<TEntry>
{
    private ListGatewayResult(ListOutcome outcome, IReadOnlyList<TEntry>? entries)
    {
        Outcome = outcome;
        Entries = entries;
    }

    public ListOutcome Outcome
    {
        get;
    }

    public IReadOnlyList<TEntry>? Entries
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Entries))]
    public bool IsListed => Outcome == ListOutcome.Listed;

    public static ListGatewayResult<TEntry> Listed(IReadOnlyList<TEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        return new ListGatewayResult<TEntry>(ListOutcome.Listed, entries);
    }

    public static ListGatewayResult<TEntry> Failed(ListOutcome outcome)
    {
        if (outcome == ListOutcome.Listed || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new ListGatewayResult<TEntry>(outcome, null);
    }
}
