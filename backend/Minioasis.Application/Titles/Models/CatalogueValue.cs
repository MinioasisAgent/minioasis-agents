namespace Minioasis.Application.Titles.Models;

/// <summary>
/// One entry of a list that the library system keeps for titles: a material type or a language.
/// </summary>
/// <param name="Code">The code, never empty.</param>
/// <param name="Description">Its description, which may be missing or empty.</param>
public sealed record CatalogueValue(string Code, string? Description);
