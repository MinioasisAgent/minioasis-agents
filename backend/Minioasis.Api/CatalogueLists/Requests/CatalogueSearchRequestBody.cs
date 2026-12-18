namespace Minioasis.Api.CatalogueLists.Requests;

/// <summary>
/// The body of a search of a catalogue list (brief 026, part 3). Application checks the text and the range of the
/// page number and the page size (CD-002).
/// </summary>
internal sealed record CatalogueSearchRequestBody(string? Text, int? Page, int? PageSize);
