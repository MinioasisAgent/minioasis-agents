namespace Minioasis.Application.Patrons.Outcomes;

/// <summary>
/// The outcome of a write of a patron type to the library system: the create of its patron category or the set of
/// its limits (brief 004, part 3, "How Koha's answers are translated").
/// </summary>
public enum PatronTypeWriteOutcome
{
    /// <summary>The library system answered as the first rows of the translation table say for the write.</summary>
    Written = 1,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
