namespace Minioasis.Application.CatalogueLists.Outcomes;

/// <summary>
/// What can happen when the gateway is asked whether a title or a copy uses an entry of a catalogue list (brief 033,
/// part 3, rule 3).
/// </summary>
public enum CatalogueEntryUseOutcome
{
    /// <summary>No title and no copy holds the entry's number.</summary>
    Unused = 1,

    /// <summary>At least one title or copy holds the entry's number.</summary>
    Used,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
