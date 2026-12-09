using Minioasis.Application.Shared.Outcomes;

namespace Minioasis.Koha.Shared.Failures;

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
