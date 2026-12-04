using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Responses;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Members.Results;

/// <summary>
/// The gateway's answer to a read: the member's record when it was found, otherwise the outcome.
/// </summary>
public sealed class GetMemberGatewayResult
{
    private GetMemberGatewayResult(GetMemberOutcome outcome, GetMemberResponse? member)
    {
        Outcome = outcome;
        Member = member;
    }

    public GetMemberOutcome Outcome
    {
        get;
    }

    public GetMemberResponse? Member
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Member))]
    public bool IsFound => Outcome == GetMemberOutcome.Found;

    public static GetMemberGatewayResult Found(GetMemberResponse member)
    {
        ArgumentNullException.ThrowIfNull(member);
        return new GetMemberGatewayResult(GetMemberOutcome.Found, member);
    }

    public static GetMemberGatewayResult Failed(GetMemberOutcome outcome)
    {
        if (outcome == GetMemberOutcome.Found || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new GetMemberGatewayResult(outcome, null);
    }
}
