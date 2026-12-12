using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Patrons.UseCases;

/// <summary>
/// The error of a mark that the library system did not store or delete (brief 030, part 5: the error of brief 001).
/// </summary>
internal static class PatronMarkRules
{
    public static ApplicationErrorDefinition ErrorOf(PatronMarkOutcome outcome) => outcome switch
    {
        PatronMarkOutcome.AuthenticationFailed => KohaErrorDefinitions.AuthenticationFailed,
        PatronMarkOutcome.InvalidResponse => KohaErrorDefinitions.InvalidResponse,
        PatronMarkOutcome.Unavailable => KohaErrorDefinitions.Unavailable,
        _ => throw new InvalidOperationException($"The gateway returned the unexpected outcome {outcome}."),
    };
}
