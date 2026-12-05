using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Members.Results;

/// <summary>
/// The gateway's answer to a create: the member when it was added, otherwise the outcome.
/// </summary>
public sealed class AddMemberGatewayResult
{
    private AddMemberGatewayResult(AddMemberOutcome outcome, AddedMember? member)
    {
        Outcome = outcome;
        Member = member;
    }

    public AddMemberOutcome Outcome
    {
        get;
    }

    public AddedMember? Member
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Member))]
    public bool IsAdded => Outcome == AddMemberOutcome.Added;

    public static AddMemberGatewayResult Added(AddedMember member)
    {
        ArgumentNullException.ThrowIfNull(member);
        return new AddMemberGatewayResult(AddMemberOutcome.Added, member);
    }

    public static AddMemberGatewayResult Failed(AddMemberOutcome outcome)
    {
        if (outcome == AddMemberOutcome.Added || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new AddMemberGatewayResult(outcome, null);
    }
}
