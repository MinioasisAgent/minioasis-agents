using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Members.Results;

/// <summary>
/// The gateway's answer: the limits of each member type for which Koha holds rules of its own, or the outcome that
/// prevented the read.
/// </summary>
public sealed class ListMemberTypeLimitsGatewayResult
{
    private ListMemberTypeLimitsGatewayResult(
        ListMemberTypeLimitsOutcome outcome,
        IReadOnlyDictionary<string, StoredMemberTypeLimits>? limitsByCode)
    {
        Outcome = outcome;
        LimitsByCode = limitsByCode;
    }

    public ListMemberTypeLimitsOutcome Outcome
    {
        get;
    }

    /// <summary>
    /// The limits, keyed by the code of the member type, compared with regard to letter case. A member type without
    /// an entry has no rules of its own (<see cref="StoredMemberTypeLimits.NotSet"/>).
    /// </summary>
    public IReadOnlyDictionary<string, StoredMemberTypeLimits>? LimitsByCode
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(LimitsByCode))]
    public bool IsListed => Outcome == ListMemberTypeLimitsOutcome.Listed;

    public static ListMemberTypeLimitsGatewayResult Listed(IReadOnlyDictionary<string, StoredMemberTypeLimits> limitsByCode)
    {
        ArgumentNullException.ThrowIfNull(limitsByCode);
        return new ListMemberTypeLimitsGatewayResult(ListMemberTypeLimitsOutcome.Listed, limitsByCode);
    }

    public static ListMemberTypeLimitsGatewayResult Failed(ListMemberTypeLimitsOutcome outcome)
    {
        if (outcome == ListMemberTypeLimitsOutcome.Listed || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new ListMemberTypeLimitsGatewayResult(outcome, null);
    }
}
