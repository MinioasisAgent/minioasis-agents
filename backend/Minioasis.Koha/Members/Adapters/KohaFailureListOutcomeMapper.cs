using Minioasis.Application.Members.Outcomes;
using Minioasis.Koha.Shared.Failures;

namespace Minioasis.Koha.Members.Adapters;

/// <summary>
/// Converts a <see cref="KohaFailure"/> into the outcome of a list gateway.
/// </summary>
internal static class KohaFailureListOutcomeMapper
{
    public static ListOutcome ToListOutcome(KohaFailure failure) => failure switch
    {
        KohaFailure.AuthenticationFailed => ListOutcome.AuthenticationFailed,
        KohaFailure.Unavailable => ListOutcome.Unavailable,
        _ => ListOutcome.InvalidResponse,
    };
}
