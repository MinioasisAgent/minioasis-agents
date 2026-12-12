using Minioasis.Application.CatalogueLists.Models;

namespace Minioasis.Application.CatalogueLists.Requests;

/// <summary>
/// The input to remove an entry from a catalogue list: the list that the route names, and the entry's number exactly
/// as it appeared in the route, not yet validated (brief 026, part 3).
/// </summary>
public sealed record DeleteCatalogueEntryRequest(CatalogueList List, string? Id);
