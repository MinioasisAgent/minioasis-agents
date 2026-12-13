using Minioasis.Application.CatalogueLists.Models;

namespace Minioasis.Application.CatalogueLists.Requests;

/// <summary>
/// The input to rename an entry of a catalogue list: the list that the route names, the entry's number exactly as it
/// appeared in the route, and the new name as the client sent it, none of them validated yet (brief 033, part 3). The
/// name is <c>null</c> when the body could not be read as a JSON object whose <c>name</c> is a string.
/// </summary>
public sealed record RenameCatalogueEntryRequest(CatalogueList List, string? Id, string? Name);
