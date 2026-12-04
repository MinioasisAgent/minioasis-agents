using Minioasis.Application.Members.Outcomes;

namespace Minioasis.Koha.Members.Adapters;

internal static class ListOutcomes
{
    public static ListOutcome Of(KohaFailure failure) => failure switch
    {
        KohaFailure.AuthenticationFailed => ListOutcome.AuthenticationFailed,
        KohaFailure.Unavailable => ListOutcome.Unavailable,
        _ => ListOutcome.InvalidResponse,
    };
}
