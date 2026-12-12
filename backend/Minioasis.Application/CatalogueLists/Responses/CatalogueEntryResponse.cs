namespace Minioasis.Application.CatalogueLists.Responses;

/// <summary>
/// One entry of a catalogue list: its number, as a decimal string, and its name (the contract's <c>CatalogueEntry</c>).
/// </summary>
public sealed record CatalogueEntryResponse(string Id, string Name);
