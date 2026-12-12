namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// One value that a patron's group may have, as the library system holds it.
/// </summary>
/// <param name="Code">The value, never empty.</param>
/// <param name="Description">Its description, which may be missing or empty.</param>
public sealed record GroupValue(string Code, string? Description);
