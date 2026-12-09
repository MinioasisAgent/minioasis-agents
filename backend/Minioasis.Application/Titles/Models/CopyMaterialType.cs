namespace Minioasis.Application.Titles.Models;

/// <summary>
/// The material type of one copy of a title, as the library system holds it (brief 014, rule 4).
/// </summary>
/// <param name="CopyId">The copy's number in the library system, always positive.</param>
/// <param name="MaterialTypeId">The copy's own material type, or null when it has none.</param>
public sealed record CopyMaterialType(int CopyId, string? MaterialTypeId);
