using Minioasis.Application.CatalogueLists.Models;

namespace Minioasis.Application.CatalogueLists.Requests;

/// <summary>
/// The input to add an entry to a catalogue list: the list that the route names, and the name as the client sent it,
/// not yet validated (brief 026, part 3). The name is <c>null</c> when it is missing or null.
/// </summary>
public sealed record AddCatalogueEntryRequest(CatalogueList List, string? Name);
