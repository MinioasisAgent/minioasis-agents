namespace Minioasis.Application.History.Models;

/// <summary>A copy that the library system holds: its number, its barcode or <c>null</c>, and its title's number.</summary>
public sealed record HistoryCopy(int Number, string? Barcode, int TitleNumber);
