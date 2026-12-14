namespace Minioasis.Application.History.Models;

/// <summary>A title that the library system holds: its number, and its title, <c>245 $a</c>, or <c>null</c>.</summary>
public sealed record HistoryTitle(int Number, string? Title);
