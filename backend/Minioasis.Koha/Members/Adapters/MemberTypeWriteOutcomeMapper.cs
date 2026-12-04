using Minioasis.Application.Members.Outcomes;

namespace Minioasis.Koha.Members.Adapters;

/// <summary>
/// Maps a failure of a Koha write of a member type to the outcome that the gateway returns (brief 004, part 3).
/// </summary>
internal static class MemberTypeWriteOutcomeMapper
{
    public static MemberTypeWriteOutcome FromFailure(KohaFailure failure) => failure switch
    {
        KohaFailure.AuthenticationFailed => MemberTypeWriteOutcome.AuthenticationFailed,
        KohaFailure.Unavailable => MemberTypeWriteOutcome.Unavailable,
        _ => MemberTypeWriteOutcome.InvalidResponse,
    };
}
