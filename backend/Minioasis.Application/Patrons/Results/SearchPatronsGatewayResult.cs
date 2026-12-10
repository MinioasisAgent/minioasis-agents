using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Patrons.Results;

/// <summary>
/// The gateway's answer to a search: the number of all matches and the patrons it returned, otherwise the outcome.
/// </summary>
public sealed class SearchPatronsGatewayResult
{
    private SearchPatronsGatewayResult(ListOutcome outcome, int total, IReadOnlyList<FoundPatron>? patrons)
    {
        Outcome = outcome;
        Total = total;
        Patrons = patrons;
    }

    public ListOutcome Outcome
    {
        get;
    }

    /// <summary>The number of all patrons that match, which can be more than the patrons returned.</summary>
    public int Total
    {
        get;
    }

    public IReadOnlyList<FoundPatron>? Patrons
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Patrons))]
    public bool IsListed => Outcome == ListOutcome.Listed;

    public static SearchPatronsGatewayResult Listed(int total, IReadOnlyList<FoundPatron> patrons)
    {
        ArgumentNullException.ThrowIfNull(patrons);
        ArgumentOutOfRangeException.ThrowIfLessThan(total, patrons.Count);
        return new SearchPatronsGatewayResult(ListOutcome.Listed, total, patrons);
    }

    public static SearchPatronsGatewayResult Failed(ListOutcome outcome)
    {
        if (outcome == ListOutcome.Listed || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new SearchPatronsGatewayResult(outcome, 0, null);
    }
}
