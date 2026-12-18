namespace Minioasis.Application.Reservations.Models;

/// <summary>
/// Every copy of a title, and the title itself, as the library system holds them (brief 023, part 3, rule 3).
/// </summary>
/// <param name="Title">The title, or <c>null</c> when the title has none or no copy.</param>
public sealed record TitleCopies(string? Title, IReadOnlyList<TitleCopy> Copies);
