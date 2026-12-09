using Minioasis.Application.Members.Outcomes;
using Minioasis.Koha.Shared.Failures;

namespace Minioasis.Koha.Members.Adapters;

/// <summary>
/// Converts a <see cref="KohaFailure"/> into the outcome of a gateway that writes a member type (brief 004, part 3).
/// </summary>
internal static class KohaFailureMemberTypeWriteOutcomeMapper
{
    public static MemberTypeWriteOutcome ToMemberTypeWriteOutcome(KohaFailure failure) => failure switch
    {
        KohaFailure.AuthenticationFailed => MemberTypeWriteOutcome.AuthenticationFailed,
        KohaFailure.Unavailable => MemberTypeWriteOutcome.Unavailable,
        _ => MemberTypeWriteOutcome.InvalidResponse,
    };
}
