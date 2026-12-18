namespace Minioasis.Application.Titles.Models;

/// <summary>
/// The source that a copy holds now, read before the copy is saved (brief 026, part 3, <c>updateCopy</c>).
/// </summary>
/// <param name="Source">The copy's source as the library system holds it, or <c>null</c> when it has none.</param>
public sealed record CopySource(string? Source);
