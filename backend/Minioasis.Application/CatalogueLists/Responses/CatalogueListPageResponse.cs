namespace Minioasis.Application.CatalogueLists.Responses;

/// <summary>
/// One page of the result of a search of a catalogue list: the number of all matching entries, and the entries of the
/// page in alphabetical order of the name (the contract's <c>CatalogueListPage</c>).
/// </summary>
public sealed record CatalogueListPageResponse(int Total, IReadOnlyList<CatalogueEntryResponse> Entries);
