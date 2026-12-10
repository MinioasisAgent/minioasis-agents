using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Koha.Shared.Failures;

namespace Minioasis.Koha.Patrons.Adapters;

/// <summary>
/// Converts a <see cref="KohaFailure"/> into the outcome of a gateway that writes a patron type (brief 004, part 3).
/// </summary>
internal static class KohaFailurePatronTypeWriteOutcomeMapper
{
    public static PatronTypeWriteOutcome ToPatronTypeWriteOutcome(KohaFailure failure) => failure switch
    {
        KohaFailure.AuthenticationFailed => PatronTypeWriteOutcome.AuthenticationFailed,
        KohaFailure.Unavailable => PatronTypeWriteOutcome.Unavailable,
        _ => PatronTypeWriteOutcome.InvalidResponse,
    };
}
