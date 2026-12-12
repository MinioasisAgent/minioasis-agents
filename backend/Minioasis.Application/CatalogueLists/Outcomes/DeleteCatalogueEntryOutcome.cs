namespace Minioasis.Application.CatalogueLists.Outcomes;

/// <summary>
/// What can happen when the gateway is asked to delete an entry of a catalogue list (brief 026, part 3, rules 4 and 7).
/// </summary>
public enum DeleteCatalogueEntryOutcome
{
    Deleted = 1,
    NotFound,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
