namespace Minioasis.Application.Members.Models;

/// <summary>
/// One value that a member's group may have, as the library system holds it.
/// </summary>
/// <param name="Code">The value, never empty.</param>
/// <param name="Description">Its description, which may be missing or empty.</param>
public sealed record GroupValue(string Code, string? Description);
