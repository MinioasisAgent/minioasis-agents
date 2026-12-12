namespace Minioasis.Application.CatalogueLists.Models;

/// <summary>
/// One entry of a catalogue list as the library system holds it.
/// </summary>
/// <param name="Id">The entry's number in the library system, always positive.</param>
/// <param name="Name">The entry's name, spelled as the library system holds it.</param>
public sealed record CatalogueEntry(int Id, string Name);
