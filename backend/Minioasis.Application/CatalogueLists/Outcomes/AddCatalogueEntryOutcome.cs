namespace Minioasis.Application.CatalogueLists.Outcomes;

/// <summary>
/// What can happen when the gateway is asked to create an entry of a catalogue list (brief 026, part 3, rule 7).
/// </summary>
public enum AddCatalogueEntryOutcome
{
    Added = 1,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
