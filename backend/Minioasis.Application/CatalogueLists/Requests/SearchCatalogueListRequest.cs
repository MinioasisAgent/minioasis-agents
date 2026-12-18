using Minioasis.Application.CatalogueLists.Models;

namespace Minioasis.Application.CatalogueLists.Requests;

/// <summary>
/// The input to search a catalogue list: the list that the route names, and the text, the page number, and the page
/// size as the client sent them, not yet validated (brief 026, part 3). A value is <c>null</c> when it is missing or
/// null.
/// </summary>
public sealed record SearchCatalogueListRequest(CatalogueList List, string? Text, int? Page, int? PageSize);
