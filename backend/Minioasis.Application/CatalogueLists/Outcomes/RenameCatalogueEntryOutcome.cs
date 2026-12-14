namespace Minioasis.Application.CatalogueLists.Outcomes;

/// <summary>
/// What can happen when the gateway is asked to give an entry of a catalogue list a new name (brief 033, part 3, rule 4).
/// </summary>
public enum RenameCatalogueEntryOutcome
{
    Renamed = 1,
    NotFound,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
