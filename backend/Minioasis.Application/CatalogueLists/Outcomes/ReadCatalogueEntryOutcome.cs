namespace Minioasis.Application.CatalogueLists.Outcomes;

/// <summary>
/// What can happen when the gateway is asked to read one entry before it is removed (brief 026, part 3, rule 4).
/// </summary>
public enum ReadCatalogueEntryOutcome
{
    Found = 1,
    NotFound,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
