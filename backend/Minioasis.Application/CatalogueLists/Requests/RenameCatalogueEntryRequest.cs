using Minioasis.Application.CatalogueLists.Models;

namespace Minioasis.Application.CatalogueLists.Requests;

/// <summary>
/// The input to rename an entry of a catalogue list: the list that the route names, the entry's number exactly as it
/// appeared in the route, and the new name as the client sent it, none of them validated yet (brief 033, part 3). The
/// name is <c>null</c> when it is missing or null.
/// </summary>
public sealed record RenameCatalogueEntryRequest(CatalogueList List, string? Id, string? Name);
