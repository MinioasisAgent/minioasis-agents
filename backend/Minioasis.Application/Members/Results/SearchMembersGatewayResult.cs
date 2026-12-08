using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Members.Results;

/// <summary>
/// The gateway's answer to a search: the number of all matches and the members it returned, otherwise the outcome.
/// </summary>
public sealed class SearchMembersGatewayResult
{
    private SearchMembersGatewayResult(ListOutcome outcome, int total, IReadOnlyList<FoundMember>? members)
    {
        Outcome = outcome;
        Total = total;
        Members = members;
    }

    public ListOutcome Outcome
    {
        get;
    }

    /// <summary>The number of all members that match, which can be more than the members returned.</summary>
    public int Total
    {
        get;
    }

    public IReadOnlyList<FoundMember>? Members
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Members))]
    public bool IsListed => Outcome == ListOutcome.Listed;

    public static SearchMembersGatewayResult Listed(int total, IReadOnlyList<FoundMember> members)
    {
        ArgumentNullException.ThrowIfNull(members);
        ArgumentOutOfRangeException.ThrowIfLessThan(total, members.Count);
        return new SearchMembersGatewayResult(ListOutcome.Listed, total, members);
    }

    public static SearchMembersGatewayResult Failed(ListOutcome outcome)
    {
        if (outcome == ListOutcome.Listed || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new SearchMembersGatewayResult(outcome, 0, null);
    }
}
