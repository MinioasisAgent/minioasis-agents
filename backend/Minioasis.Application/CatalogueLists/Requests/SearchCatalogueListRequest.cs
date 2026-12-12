using Minioasis.Application.CatalogueLists.Models;

namespace Minioasis.Application.CatalogueLists.Requests;

/// <summary>
/// The input to search a catalogue list: the list that the route names, and the text, the page number, and the page
/// size as the client sent them, not yet validated (brief 026, part 3). The text is <c>null</c> when the body could
/// not be read as a JSON object whose <c>text</c> is a string and whose <c>page</c> and <c>pageSize</c> are whole
/// numbers.
/// </summary>
public sealed record SearchCatalogueListRequest(CatalogueList List, string? Text, int Page, int PageSize)
{
    /// <summary>A body that is not a JSON object, or that misses a field or holds one of the wrong type.</summary>
    public static SearchCatalogueListRequest Malformed(CatalogueList list) => new(list, null, 0, 0);
}
