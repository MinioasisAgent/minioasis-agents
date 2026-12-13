namespace Minioasis.Application.CatalogueLists.Models;

/// <summary>
/// An entry that the library system holds, with the catalogue list that it belongs to (brief 032, part 3, rules 3 and
/// 5).
/// </summary>
/// <param name="Id">The entry's number in the library system, always positive.</param>
/// <param name="Name">The entry's name, spelled as the library system holds it.</param>
/// <param name="List">The catalogue list that the entry belongs to, or <c>null</c> when it belongs to none of them.</param>
public sealed record CatalogueEntryOfList(int Id, string Name, CatalogueList? List);
