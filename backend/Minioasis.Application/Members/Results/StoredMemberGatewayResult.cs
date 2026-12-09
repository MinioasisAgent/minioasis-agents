using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Members.Results;

/// <summary>
/// The gateway's answer to the read before an edit: the patron when it was found, otherwise the outcome.
/// </summary>
public sealed class StoredMemberGatewayResult
{
    private StoredMemberGatewayResult(GetMemberOutcome outcome, StoredMember? member)
    {
        Outcome = outcome;
        Member = member;
    }

    public GetMemberOutcome Outcome
    {
        get;
    }

    public StoredMember? Member
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Member))]
    public bool IsFound => Outcome == GetMemberOutcome.Found;

    public static StoredMemberGatewayResult Found(StoredMember member)
    {
        ArgumentNullException.ThrowIfNull(member);
        return new StoredMemberGatewayResult(GetMemberOutcome.Found, member);
    }

    public static StoredMemberGatewayResult Failed(GetMemberOutcome outcome)
    {
        if (outcome == GetMemberOutcome.Found || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new StoredMemberGatewayResult(outcome, null);
    }
}
